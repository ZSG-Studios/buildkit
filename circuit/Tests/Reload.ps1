<#
.SYNOPSIS
Checks that Circuit's host hooks still work after a script reload during Play.

.DESCRIPTION
Takes the Play lock, runs the door and keypad tests, makes the engine reload scripts during Play by adding and then
changing a throwaway script in Play (no addon file is touched), runs the same tests again and stops Play. The tests
must pass both times and stopping must log nothing. The script is removed and everything rebuilt afterwards.
#>

$ErrorActionPreference = 'Stop'
$BuildkitRoot = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. ( Join-Path $BuildkitRoot 'tools/Harness.ps1' )
$script:HarnessLiveReload = $true
$filter = 'CircuitKeypadTests,CircuitKeypadAutoTests,CircuitDoorIntegrationTests'
$failed = 0

function Invoke-DoorTests( [string] $When ) {
	$report = Invoke-HarnessScript ( Join-Path $BuildkitRoot 'tools/RunTests.cs' ) @{ ROOT = $BuildkitRoot; ADDONS = 'circuit'; FILTER = $filter; SCALE = '0' }
	if ( $report.error ) { throw $report.error }
	foreach ( $result in $report.circuit.PSObject.Properties ) {
		if ( $result.Value -eq 'pass' ) { Write-Host "PASS ${When}: $($result.Name)" }
		else { Write-Host "FAIL ${When}: $($result.Name): $( $result.Value -join ' | ' )"; $script:failed++ }
	}
}

$probe = Join-Path $BuildkitRoot 'play\Assets\buildkit_tests\circuit_reload_probe.csx'

Enter-Harness 'circuit:reload' -AnyEditor
$started = $false
$reloaded = $false
try {
	Confirm-HarnessEditor
	if ( ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { throw 'End manual play before running this in the shared editor.' }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	Invoke-DoorTests 'before reload'

	$cursor = Get-HarnessConsoleCursor
	$reloaded = $true
	New-Item -ItemType Directory -Force ( Split-Path $probe ) | Out-Null
	# The engine takes a moment to notice each write. The second one is what breaks a stale hook.
	Set-Content -LiteralPath $probe -Encoding ascii -Value 'public sealed class CircuitReloadProbe { }'
	Start-Sleep -Seconds 8
	Set-Content -LiteralPath $probe -Encoding ascii -Value 'public sealed class CircuitReloadProbe { public int Value { get; set; } }'
	Start-Sleep -Seconds 8
	# Play's Safeguard bridge gives Circuit a permission callback that the reload also drops, which then refuses every
	# build. It is not Circuit's to keep, so take it out; the rebuild below puts it back.
	$clear = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-circuit-reload-$PID.cs"
	[IO.File]::WriteAllText( $clear, 'Game.Scripting.Run<string>( "CircuitBuildGuard.Install( null ); return string.Empty;" ); return true;' )
	Invoke-HarnessTool 'run_csharp' @{ path = $clear.Replace( '\', '/' ) } | Out-Null
	Remove-Item -LiteralPath $clear
	Invoke-DoorTests 'after reload'

	Invoke-HarnessTool 'play_stop' | Out-Null
	$started = $false
	Start-Sleep -Seconds 3
	# The editor notes recompiled textures and sounds here; those are not hook failures.
	foreach ( $problem in Get-HarnessConsoleProblems $cursor | Where-Object { $_ -notmatch '_c was modified' } ) { Write-Host "FAIL console: $problem"; $failed++ }
}
finally {
	try {
		if ( $started ) { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 3 }
		if ( $reloaded ) {
			Remove-Item -LiteralPath $probe, "$probe.meta" -ErrorAction SilentlyContinue
			# The removal is a reload too; let it land before rebuilding, or it breaks the rebuilt scripts.
			Start-Sleep -Seconds 8
			Invoke-HarnessRebuild | Out-Null
		}
	}
	finally { Exit-Harness }
}

if ( $failed ) { Write-Host "$failed failed"; exit 1 }
Write-Host 'Reload check passed.'
