<#
.SYNOPSIS
Checks that Safeguard's and Access's host hooks still work after a script reload during Play.

.DESCRIPTION
Takes the Play lock and checks the Utilities menu, the keypad provider, the build guards and the Access hooks. It then
makes the engine reload scripts during Play by adding and changing a throwaway script in Play (no addon file is
touched), checks the same things again and stops Play. Both passes must succeed. The script is removed and everything
rebuilt afterwards.
#>

$ErrorActionPreference = 'Stop'
$BuildkitRoot = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. ( Join-Path $BuildkitRoot 'tools/Harness.ps1' )
$script:HarnessLiveReload = $true
$filter = 'SafeguardExtensionTests,AccessTests,AccessKeysTests,BuildkitSafeguardTests'
$failed = 0

# The menu handler is the one hook no test drives: a read must still be answered by the host.
$menu = @'
return new { reply = Game.Scripting.Run<string>( "SafeguardMenu.Request( \"read\", System.Guid.Empty, System.Guid.Empty, \"\", 0 ); return SafeguardMenu.State().Reply;" ) };
'@

function Invoke-Checks( [string] $When ) {
	$report = Invoke-HarnessScript ( Join-Path $BuildkitRoot 'tools/RunTests.cs' ) @{ ROOT = $BuildkitRoot; ADDONS = 'safeguard,access,integration'; FILTER = $filter; SCALE = '0' }
	if ( $report.error ) { throw $report.error }
	foreach ( $addon in $report.PSObject.Properties ) {
		foreach ( $result in $addon.Value.PSObject.Properties ) {
			if ( $result.Value -eq 'pass' ) { Write-Host "PASS ${When}: $($result.Name)" }
			else { Write-Host "FAIL ${When}: $($result.Name): $( $result.Value -join ' | ' )"; $script:failed++ }
		}
	}
	$probe = Join-Path ( [IO.Path]::GetTempPath() ) ( 'safeguard-menu-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $probe, $menu )
	try { $reply = ( Invoke-HarnessScript $probe ).reply }
	finally { Remove-Item -LiteralPath $probe -ErrorAction SilentlyContinue }
	if ( $reply -like 'admin=*' -and $reply -notmatch 'result=(denied|busy)' ) { Write-Host "PASS ${When}: Utilities menu read" }
	else { Write-Host "FAIL ${When}: Utilities menu read answered '$reply'"; $script:failed++ }
}

$probeScript = Join-Path $BuildkitRoot 'play\Assets\buildkit_tests\safeguard_reload_probe.csx'

Enter-Harness 'safeguard:reload' -AnyEditor
$started = $false
$reloaded = $false
try {
	Confirm-HarnessEditor
	if ( ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { throw 'End manual play before running this in the shared editor.' }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	Invoke-Checks 'before reload'

	$reloaded = $true
	New-Item -ItemType Directory -Force ( Split-Path $probeScript ) | Out-Null
	# The engine takes a moment to notice each write. The second one is what breaks a stale hook.
	Set-Content -LiteralPath $probeScript -Encoding ascii -Value 'public sealed class SafeguardReloadProbe { }'
	Start-Sleep -Seconds 8
	Set-Content -LiteralPath $probeScript -Encoding ascii -Value 'public sealed class SafeguardReloadProbe { public int Value { get; set; } }'
	Start-Sleep -Seconds 8
	Invoke-Checks 'after reload'
}
finally {
	try {
		if ( $started ) { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 3 }
		if ( $reloaded ) {
			Remove-Item -LiteralPath $probeScript, "$probeScript.meta" -ErrorAction SilentlyContinue
			# The removal is a reload too; let it land before rebuilding, or it breaks the rebuilt scripts.
			Start-Sleep -Seconds 8
			Invoke-HarnessRebuild | Out-Null
		}
	}
	finally { Exit-Harness }
}

if ( $failed ) { Write-Host "$failed failed"; exit 1 }
Write-Host 'Reload check passed.'
