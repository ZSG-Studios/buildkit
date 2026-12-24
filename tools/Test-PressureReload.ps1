<#
Proves that the shared pressure sample (shared/server/FixedPressure.server.csx.tmpl) still lets bulk work run
after a script reload, which leaves the engine holding Scene.AddHook hooks that call nothing. A plain hook beside
it shows that the reload really killed one.

  powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-PressureReload.ps1
#>
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
$script:HarnessLiveReload = $true

$probeFile = Join-Path $BuildkitRoot 'play\Assets\buildkit_tests\pressure_reload_probe.csx'
$temp = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-pressure-reload-$PID"
New-Item -ItemType Directory -Force $temp | Out-Null

function New-Probe( [string] $addon ) {
	@"
public sealed class ${addon}PressureProbe : Component
{
	public readonly ${addon}FixedPressure Pressure = new();
	public int Free; public int Held; public int Plain; System.IDisposable plain; void Count() => Plain++;
	protected override void OnStart() { Pressure.Attach( Scene ); plain = Scene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, 0, Count, "Probe", "Count" ); }
	protected override void OnFixedUpdate() { ${addon}TickMeter.BeginTick( 20 ); if ( Pressure.Busy() ) Held++; else Free++; ${addon}TickMeter.EndTick(); }
}
"@
}

function Invoke-Step( [string] $code ) {
	$file = Join-Path $temp 'step.cs'
	[IO.File]::WriteAllText( $file, $code )
	Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace( '\', '/' ) }
}

$read = @"
var lines = new List<string>();
foreach ( var c in Game.ActiveScene.GetAllComponents<Component>().Where( x => x.GetType().Name.EndsWith( "PressureProbe" ) ).OrderBy( x => x.GetType().Name ) )
{
	var names = new[] { "Free", "Held", "Plain" };
	lines.Add( c.GetType().Name + " " + string.Join( " ", names.Select( n => n + "=" + c.GetType().GetField( n ).GetValue( c ) ) ) );
	foreach ( var n in names ) c.GetType().GetField( n ).SetValue( c, 0 );
}
return string.Join( ";", lines );
"@

$failed = 0
$started = $false
Enter-Harness 'pressure-reload'
try {
	Invoke-HarnessRebuild | Out-Null
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	Start-Sleep -Seconds 5

	foreach ( $addon in 'Circuit', 'Stack' ) {
		$source = Join-Path $temp "$addon.csx"
		[IO.File]::WriteAllText( $source, ( New-Probe $addon ) )
		$added = Invoke-Step "var r = Game.Scripting.LoadFile( `"probe/$addon.csx`", System.IO.File.ReadAllText( @`"$source`" ) ); if ( !r.Success ) return string.Join( `";`", r.Diagnostics ); new GameObject( true, `"$addon probe`" ).Components.Create( Game.TypeLibrary.GetType( `"${addon}PressureProbe`" ) ); return `"added`";"
		if ( "$added".Trim() -ne 'added' ) { throw "$addon probe: $added" }
	}

	Start-Sleep -Seconds 2; Invoke-Step $read | Out-Null; Start-Sleep -Seconds 2
	$before = "$( Invoke-Step $read )"

	New-Item -ItemType Directory -Force ( Split-Path $probeFile ) | Out-Null
	Set-Content -LiteralPath $probeFile -Encoding ascii -Value 'public sealed class PressureReloadProbe { }'
	Start-Sleep -Seconds 8
	Set-Content -LiteralPath $probeFile -Encoding ascii -Value 'public sealed class PressureReloadProbe { public int Value { get; set; } }'
	Start-Sleep -Seconds 8
	Invoke-Step $read | Out-Null; Start-Sleep -Seconds 3
	$after = "$( Invoke-Step $read )"

	foreach ( $addon in 'Circuit', 'Stack' ) {
		foreach ( $pass in @( @( 'before', $before ), @( 'after', $after ) ) ) {
			$match = [regex]::Match( $pass[1], "${addon}PressureProbe Free=(\d+) Held=(\d+) Plain=(\d+)" )
			$free = if ( $match.Success ) { [int] $match.Groups[1].Value } else { 0 }
			$held = if ( $match.Success ) { [int] $match.Groups[2].Value } else { 0 }
			$ok = $free -gt 10 -and $free -gt $held * 4
			if ( $pass[0] -eq 'after' ) { $ok = $ok -and $match.Groups[3].Value -eq '0' }
			if ( !$ok ) { $failed++ }
			Write-Host "$( if ( $ok ) { 'PASS' } else { 'FAIL' } ) $addon $( $pass[0] ) reload: $( $match.Value )"
		}
	}
}
finally {
	try {
		if ( $started ) { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 3 }
		Remove-Item -LiteralPath $probeFile, "$probeFile.meta" -ErrorAction SilentlyContinue
		Start-Sleep -Seconds 8
		Invoke-HarnessRebuild | Out-Null
		Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
	}
	finally { Exit-Harness }
}

if ( $failed ) { Write-Host "$failed failed"; exit 1 }
Write-Host 'Pressure reload check passed.'
