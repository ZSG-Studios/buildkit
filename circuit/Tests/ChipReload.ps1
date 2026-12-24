<#
.SYNOPSIS
Checks that running chips carry on by themselves after a script reload during Play.

.DESCRIPTION
Takes the Play lock, starts counting chips, then makes the engine reload scripts twice by adding and then changing a
throwaway script in Play (no addon file is touched). After each reload every chip must be running again, with its
@persist count and owner kept. The script is removed and everything rebuilt afterwards.
#>

$ErrorActionPreference = 'Stop'
$BuildkitRoot = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. ( Join-Path $BuildkitRoot 'tools/Harness.ps1' )
$script:HarnessLiveReload = $true
$failed = 0
$probe = Join-Path $BuildkitRoot 'play\Assets\buildkit_tests\circuit_reload_probe.csx'
$call = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-chip-reload-$PID.cs"

function Invoke-Stage( [string] $Step, [string] $When ) {
	[IO.File]::WriteAllText( $call, "return Game.Scripting.Run<string>( `"return CircuitChipReloadStage.$Step();`" );" )
	$result = Invoke-HarnessTool 'run_csharp' @{ path = $call.Replace( '\', '/' ) }
	if ( "$result" -match '\bpass\b' ) { Write-Host "PASS $When" }
	else { Write-Host "FAIL ${When}: $result"; $script:failed++ }
}

Enter-Harness 'circuit:chip-reload' -AnyEditor
$started = $false
$reloaded = $false
try {
	Confirm-HarnessEditor
	if ( ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { throw 'End manual play before running this in the shared editor.' }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	Invoke-Stage 'Start' 'chips running before a reload'
	Start-Sleep -Seconds 3

	$reloaded = $true
	New-Item -ItemType Directory -Force ( Split-Path $probe ) | Out-Null
	Set-Content -LiteralPath $probe -Encoding ascii -Value 'public sealed class CircuitReloadProbe { }'
	Start-Sleep -Seconds 10
	Invoke-Stage 'Check' 'after a script was added'
	Set-Content -LiteralPath $probe -Encoding ascii -Value 'public sealed class CircuitReloadProbe { public int Value { get; set; } }'
	Start-Sleep -Seconds 10
	Invoke-Stage 'Check' 'after a script was changed'
	Invoke-Stage 'Stop' 'cleanup'
}
finally {
	try {
		if ( $started ) { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 3 }
		Remove-Item -LiteralPath $call -ErrorAction SilentlyContinue
		if ( $reloaded ) {
			Remove-Item -LiteralPath $probe, "$probe.meta" -ErrorAction SilentlyContinue
			Start-Sleep -Seconds 8
			Invoke-HarnessRebuild | Out-Null
		}
	}
	finally { Exit-Harness }
}

if ( $failed ) { Write-Host "$failed failed"; exit 1 }
Write-Host 'Chip reload check passed.'
