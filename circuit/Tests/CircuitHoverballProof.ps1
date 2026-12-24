<#
.SYNOPSIS
Proves in Buildkit Play that a Hoverball holds harder the higher its Strength, loaded and not.
Eight rigs run at once; each is left to settle, then knocked downwards.
#>
param( [string] $Out = '' )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot '../../tools/Harness.ps1' )
$env:FACEPUNCH_ENGINE = Get-MasterEngine

$body = @'
var refusal = Game.Scripting.Run<string>( @"CircuitHoverballRig.Cleanup(); var lane = 0;
foreach ( var load in new[] { 0f, 200f } ) foreach ( var strength in new[] { 1f, 5f, 10f, 20f } )
{ var no = CircuitHoverballRig.Build( lane++, strength, load ); if ( no.Length > 0 ) return no; }
{ var two = CircuitHoverballRig.Build( lane++, 5f, 200f, 2 ); if ( two.Length > 0 ) return two; }
return """"; // __ID__" );
if ( refusal.Length > 0 ) return new { refusal, settle = new List<string>(), knock = new List<string>() };
var settle = new List<string>();
var knock = new List<string>();
for ( var i = 0; i < 60; i++ )
{
	await System.Threading.Tasks.Task.Delay( 100, cancellationToken );
	settle.Add( Game.Scripting.Run<string>( "return CircuitHoverballRig.Read(); // __ID__" ) );
}
await System.Threading.Tasks.Task.Delay( 100, cancellationToken );
Game.Scripting.Run<string>( "CircuitHoverballRig.Knock( 200 ); return \"\"; // __ID__" );
for ( var i = 0; i < 40; i++ )
{
	await System.Threading.Tasks.Task.Delay( 100, cancellationToken );
	knock.Add( Game.Scripting.Run<string>( "return CircuitHoverballRig.Read(); // __ID__" ) );
}
return new { refusal, settle, knock };
'@

Enter-Harness 'hoverball' -AnyEditor
try {
	Confirm-HarnessEditor
	Stop-HarnessLeftoverPlay
	$problems = @( Update-HarnessScripts | Where-Object { $_ -match 'circuit/' } )
	if ( $problems ) { throw "Compile: $( $problems -join '; ' )" }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	try {
		Wait-HarnessPlay
		$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'hover-' + [guid]::NewGuid() + '.cs' )
		[IO.File]::WriteAllText( $path, $body.Replace( '__ID__', [guid]::NewGuid().ToString( 'N' ) ) )
		try { $result = Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } | ConvertFrom-Json }
		finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
		if ( $Out ) {
			[IO.File]::WriteAllText( $path, 'return Game.Scripting.Run<string>( "return CircuitHoverballRig.Look(); // ' + [guid]::NewGuid().ToString( 'N' ) + '" );' )
			$camera = ( "$( Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } )" ).Trim().Trim( '"' )
			Start-Sleep -Milliseconds 500
			Write-Host "  screenshot: $( Invoke-HarnessTool 'camera_screenshot' @{ camera = $camera } )"
			Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue
		}
	} finally { try { Invoke-HarnessTool 'play_stop' | Out-Null } catch { Write-Host "play_stop: $_" } }
} finally { Exit-Harness }

if ( $result.refusal ) { Write-Host "FAIL $( $result.refusal )"; exit 1 }
$names = @( 'bare 1', 'bare 5', 'bare 10', 'bare 20', 'load 1', 'load 5', 'load 10', 'load 20', 'two 5' )
$settle = @( $result.settle | ForEach-Object { , @( $_ -split ' ' | ForEach-Object { [double] $_ } ) } )
$knock = @( $result.knock | ForEach-Object { , @( $_ -split ' ' | ForEach-Object { [double] $_ } ) } )
$sag = @(); $swing = @(); $dip = @()
for ( $i = 0; $i -lt 9; $i++ ) {
	$last = @( $settle[-10..-1] | ForEach-Object { $_[$i] } )
	$sag += $settle[-1][$i]
	$swing += ( $last | Measure-Object -Maximum -Minimum | ForEach-Object { $_.Maximum - $_.Minimum } )
	$dip += ( @( $knock | ForEach-Object { $_[$i] } ) | Measure-Object -Maximum ).Maximum - $settle[-1][$i]
	Write-Host ( '  {0,-8} sag {1,9:0.##}  still moving {2,7:0.##}  knocked down by {3,8:0.##}' -f $names[$i], $sag[$i], $swing[$i], $dip[$i] )
}

$script:failures = 0
function Assert-Hover( [bool] $Ok, [string] $What ) {
	if ( $Ok ) { Write-Host "  PASS $What" } else { Write-Host "  FAIL $What"; $script:failures++ }
}
foreach ( $start in 0, 4 ) {
	$kind = if ( $start ) { 'loaded' } else { 'unloaded' }
	Assert-Hover ( $dip[$start] -gt $dip[$start + 1] -and $dip[$start + 1] -gt $dip[$start + 2] -and $dip[$start + 2] -gt $dip[$start + 3] ) "$kind`: a knock moves it less at each higher strength"
	for ( $i = $start; $i -lt $start + 4; $i++ ) {
		Assert-Hover ( [Math]::Abs( $sag[$i] ) -lt 3 ) "$($names[$i]): holds its height"
		Assert-Hover ( $swing[$i] -lt 1 ) "$($names[$i]): comes to rest"
	}
}
Assert-Hover ( [Math]::Abs( $sag[8] ) -lt 3 -and $swing[8] -lt 1 ) "two hoverballs share the weight and hold the height"
Write-Host "$script:failures failed"
if ( $script:failures ) { exit 1 }
