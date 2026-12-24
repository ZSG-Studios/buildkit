# The build guard across a script reload: the installed rule still answers, and a lost override refuses with a reason.
# Run in the end pass: .\tools\GuardReload.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Harness.ps1')
$script:HarnessLiveReload = $true

$root = Split-Path -Parent $PSScriptRoot
foreach ( $a in 'align', 'blueprint', 'circuit', 'sign', 'stack', 'surface' ) {
	if ( -not (Select-String -LiteralPath (Join-Path $root "$a/Assets/$a/$a.lang") -SimpleMatch '"refuse.guard_lost"' -Quiet) ) { throw "$a has no refusal phrase for a lost guard" }
}

$temp = Join-Path ([IO.Path]::GetTempPath()) "buildkit-guard-reload"
New-Item -ItemType Directory -Force $temp | Out-Null

function Invoke-Step( [string] $name, [string] $code ) {
	$path = Join-Path $temp "$name.cs"
	[IO.File]::WriteAllText( $path, $code )
	$reply = (Invoke-HarnessTool 'run_csharp' @{ path = $path }) | Out-String
	"$name`: $($reply.Trim())"
	if ( $reply -match 'FAIL|rror' ) { throw "$name failed" }
}

$before = @'
if ( !Game.IsPlaying ) return "FAIL start Play first";
if ( CircuitBuildGuard.Rule() is null ) return "FAIL the Play bridge installed no rule";
var probe = new GameObject( true, "bk_guard_reload" );
// The override comes from a throwaway script, so that changing the script is what loses it.
Game.Scripting.Run<string>( "GuardReloadProbe.Install(); return \"\";" );
if ( !CircuitBuildGuard.Allows( Connection.Local, probe, false ) ) return "FAIL the override was not consulted";
return "PASS override installed";
'@
$dropped = @'
var probe = Game.ActiveScene.Directory.FindByName( "bk_guard_reload" ).FirstOrDefault();
if ( probe is null ) return "FAIL the probe is gone";
if ( CircuitBuildGuard.Allows( Connection.Local, probe, false ) ) return "FAIL the guard still allows after the override's script changed";
if ( !CircuitBuildGuard.Lost() ) return "FAIL it refuses, but does not know the override is lost, so the player gets no reason";
return "PASS the lost override refuses";
'@
$after = @'
var probe = Game.ActiveScene.Directory.FindByName( "bk_guard_reload" ).FirstOrDefault();
if ( probe is null ) return "FAIL the probe is gone";
try
{
	if ( CircuitBuildGuard.Rule() is null || CircuitBuildGuard.Lost() ) return "FAIL the rule did not survive the reload";
	// The probe is untracked, so the bridge's rule stays neutral about it.
	if ( !CircuitBuildGuard.Allows( Connection.Local, probe, false ) ) return "FAIL the rule no longer answers";
	return "PASS the rule still answers after its own script reloaded";
}
finally { probe.DestroyImmediate(); }
'@
$reload = [IO.File]::ReadAllText( (Join-Path $PSScriptRoot 'ReloadScript.cs') ).
	Replace( '__FILE__', 'circuit/server/circuitbuildguard.server.csx' ).Replace( '__CLASS__', 'CircuitBuildRule' )

$script = Join-Path $root 'play\Assets\buildkit_tests\guard_reload_probe.csx'
$source = 'public static class GuardReloadProbe { public static void Install() => CircuitBuildGuard.Install( ( who, go, duplicate ) => true ); }'
$restore = Join-Path $temp 'restore.cs'
[IO.File]::WriteAllText( $restore, 'CircuitBuildGuard.Install( null ); return "PASS";' )

Enter-Harness 'guard-reload' -Editor 1 -TimeoutSeconds 300
try {
	New-Item -ItemType Directory -Force (Split-Path $script) | Out-Null
	Set-Content -LiteralPath $script -Encoding ascii -Value $source
	Invoke-HarnessRebuild
	Invoke-HarnessTool 'play_start' @{} | Out-Null
	Start-Sleep -Seconds 8
	Invoke-Step 'before' $before
	Set-Content -LiteralPath $script -Encoding ascii -Value "$source public sealed class GuardReloadProbeChanged { }"
	Start-Sleep -Seconds 8
	Invoke-Step 'dropped' $dropped
	Invoke-Step 'restore' 'CircuitBuildGuard.Install( null ); return "PASS";'
	Invoke-Step 'reload' $reload
	Start-Sleep -Seconds 3
	Invoke-Step 'after' $after
}
finally {
	try {
		# Never leave the permissive override behind: it outlives Play and changes what later tests see.
		Invoke-HarnessTool 'run_csharp' @{ path = $restore } | Out-Null
	}
	catch { Write-Host "FAIL could not remove the override: $_" }
	finally {
		try {
			Invoke-HarnessTool 'play_stop' @{} | Out-Null
			foreach ( $file in $script, "$script.meta" ) { [IO.File]::Delete( $file ) }
			Start-Sleep -Seconds 8
			Invoke-HarnessRebuild | Out-Null
		}
		finally { Exit-Harness }
	}
}
