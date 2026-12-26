# Item 105 with real physics and two players: BuildkitDoorTwoPlayer.ps1 -EditorPid <pid of the Buildkit editor>
# Run it holding the editor's lock, with that editor in Play and hosting privately. It builds a frozen and a
# loose fading door with things on them, opens and shuts both 20 times, walks players through, uses the
# keypads, joins one guest late and saves pictures of both games to Exports/TwoPlayerDoor. It stops only the
# guest it started. Look at every picture afterwards. About a minute and a half.
param( [Parameter( Mandatory )][int] $EditorPid )
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. "$root\tools\Engine.ps1"
$env:FACEPUNCH_ENGINE = Get-MasterEngine
. "$root\tools\Harness.ps1"
. "$root\tools\Workshop\Pictures.ps1"
$out = "$root\Exports\TwoPlayerDoor"
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter *.png | Remove-Item
$script:PictureFolder = $out
$script:Lines = [Collections.Generic.List[string]]::new()

function Say( [string] $Text ) { $line = "$( Get-Date -Format HH:mm:ss ) $Text"; Write-Host $line; $script:Lines.Add( $line ) }
# Addon types are only visible inside Game.Scripting.Run.
function Invoke-Addon( [int] $On, [string] $Body ) {
	$script:HarnessEditorId = $On
	$file = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-door-' + [guid]::NewGuid().ToString('N') + '.cs' )
	[IO.File]::WriteAllText( $file, 'return Game.Scripting.Run<string>( @"' + "`n" + $Body.Replace( '"', '""' ) + "`n" + '" );', [Text.UTF8Encoding]::new( $false ) )
	try { return ( Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace('\','/') } | Out-String ).Trim().Trim( '"' ) }
	finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
}
# Pictures may show no account name, so both games show neutral ones. Again after every join.
function Hide-Names {
	foreach ( $on in @( $EditorPid; if ( $guest ) { $guest } ) ) { $script:HarnessEditorId = $on; Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null }
	$script:HarnessEditorId = $EditorPid
}
function Judge( [string] $Name, [string] $Wrong ) { Say $( if ( $Wrong ) { "FAIL | $Name | $Wrong" } else { "PASS | $Name" } ) }
function Picture( [int] $On, [string] $Name ) {
	$script:HarnessEditorId = $On
	try { Save-Picture $Name } catch { Say "FAIL | picture $Name | $_" }
}
function Stage( [string] $Call ) { Invoke-Addon $EditorPid "return BuildkitDoorStage.$Call;" }
function Doors( [bool] $Open ) { Stage "Set( $( "$Open".ToLowerInvariant() ) )" | Out-Null; Start-Sleep -Milliseconds 900 }
function Compare-Screens( [string] $Name, [int] $Guest ) {
	$a = Invoke-Addon $EditorPid 'return BuildkitDoorScreens.Read();'
	$b = Invoke-Addon $Guest 'return BuildkitDoorScreens.Read();'
	# Positions travel compressed, so they may differ by a hair. All else must match exactly.
	$number = '-?\d+\.\d\d'
	$x = @( [regex]::Matches( "$a", $number ) | ForEach-Object { [double]::Parse( $_.Value, [cultureinfo]::InvariantCulture ) } ); $y = @( [regex]::Matches( "$b", $number ) | ForEach-Object { [double]::Parse( $_.Value, [cultureinfo]::InvariantCulture ) } )
	$same = $a -and ( [regex]::Replace( "$a", $number, '#' ) -ceq [regex]::Replace( "$b", $number, '#' ) )
	for ( $i = 0; $same -and $i -lt $x.Count; $i++ ) { $same = [math]::Abs( $x[$i] - $y[$i] ) -le 0.1 }
	Judge "$Name`: both games show the same" $( if ( -not $same ) { "host: $a  ||  guest: $b" } )
}
# What the local player's view hits, and each keypad's key under it: -2 is not aimed at, -1 is between keys.
$aimed = @'
var p = Player.FindLocalPlayer(); var ray = p.EyeTransform.ForwardRay;
var hit = Game.ActiveScene.Trace.Ray( ray.Position, ray.Project( 128f ) ).IgnoreGameObjectHierarchy( p.GameObject ).Run();
var pads = string.Join( " ", Game.ActiveScene.GetAllComponents<CircuitKeypad>().Select( x => $"[key={x.AimedKey( p )} dist={ray.Position.Distance( x.WorldPosition ):0} at={x.WorldPosition:0}]" ) );
return $"eye={ray.Position:0} look={ray.Forward:0.00} player={p.WorldPosition:0} hit={(hit.GameObject.IsValid() ? hit.GameObject.Name : "nothing")} at={hit.HitPosition:0} tags={string.Join( ",", hit.Tags ?? System.Array.Empty<string>() )} {pads}";
'@
# Puts one game's player somewhere. Twice, because the view is aimed from the eyes, which follow a frame later.
function Stand( [int] $On, [string] $Where ) {
	foreach ( $n in 1, 2 ) { Invoke-Addon $On "return BuildkitDoorScreens.Stand( $Where );" | Out-Null; Start-Sleep -Milliseconds 250 }
}
$walk = @'
// Holds the walk key for the local player, as the keyboard does, and says where that ended.
var player = Game.Scripting.Run<GameObject>( "return Player.FindLocalPlayer().GameObject;" );
var token = new GameObject( true, "door_walk" );
var from = player.WorldPosition;
void Hold() { if ( token.IsValid() ) Sandbox.Input.AnalogMove = new Vector3( 1, 0, 0 ); }
using var a = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartUpdate, -1000, Hold, "door", "walk" );
using var b = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, -1000, Hold, "door", "walk" );
await Task.Delay( 1600 );
token.Destroy();
var at = player.WorldPosition;
string N( float v ) => v.ToString( "0", System.Globalization.CultureInfo.InvariantCulture );
return N( at.x ) + " " + N( at.y ) + " " + N( from.Distance( at ) );

'@
# Walks one game's player at a door's middle and says whether they got through. Being stopped counts only after reaching the door.
function Cross( [int] $On, [int] $Door, $Through, [string] $Who ) {
	$g = ( Stage "Gate( $Door )" ) -split ' '
	$lookX = [float]$g[0] + 300 * [float]$g[3]; $lookY = [float]$g[1] + 300 * [float]$g[4]
	Stand $On "$($g[0])f, $($g[1])f, $($g[2])f, ${lookX}f, ${lookY}f, $($g[2])f + 60f"
	$script:HarnessEditorId = $On
	$file = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-walk-' + [guid]::NewGuid().ToString('N') + '.cs' )
	[IO.File]::WriteAllText( $file, $walk, [Text.UTF8Encoding]::new( $false ) )
	try { $at = ( Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace('\','/') } | Out-String ).Trim().Trim( '"' ) -split ' ' }
	finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
	$past = [float]( Invoke-Addon $EditorPid "return BuildkitDoorStage.Past( $Door, $($at[0])f, $($at[1])f ).ToString( System.Globalization.CultureInfo.InvariantCulture );" )
	$ok = if ( $Through ) { $past -gt 30 } else { $past -lt 0 -and $past -gt -50 }
	Say "$Who, door $( $Door ): started 70 before it, walked $($at[2]), ended $past past it"
	if ( $null -eq $Through ) { return }
	Judge "$Who $(if ( $Through ) { 'walks through' } else { 'is stopped by' }) door $Door" $( if ( -not $ok ) { "ended $past past it" } )
}
function Show( [int] $On, [string] $Name ) {
	$g = ( Stage 'Gate( 0 )' ) -split ' '
	$x = [float]$g[0] - 170 * [float]$g[3] + 150 * [float]$g[4]; $y = [float]$g[1] - 170 * [float]$g[4] - 150 * [float]$g[3]
	$lookX = [float]$g[0] + 70 * [float]$g[3] + 150 * [float]$g[4]; $lookY = [float]$g[1] + 70 * [float]$g[4] - 150 * [float]$g[3]
	Stand $On "${x}f, ${y}f, $($g[2])f, ${lookX}f, ${lookY}f, $($g[2])f + 55f"
	Start-Sleep -Milliseconds 700
	Picture $On $Name
}

$guest = 0
try {
	Hide-Names
	Judge 'the stage was built' ( Stage 'Build()' )
	Start-Sleep 4
	Judge 'everything settled and marked' ( Stage 'Mark()' )
	Show $EditorPid 'door-host-before'

	Doors $true
	Judge 'open: nothing moved' ( Stage 'Judge( true )' )
	Show $EditorPid 'door-host-open'
	Cross $EditorPid 0 $true 'the host'
	Cross $EditorPid 1 $true 'the host'
	$front = ( Stage 'Front( 0 )' ) -split ' '
	Stand $EditorPid "$($front[0])f, $($front[1])f, $($front[2])f, $($front[3])f, $($front[4])f, $($front[5])f"
	$said = ( Stage 'UseKeypads()' ) -split '; ' | Where-Object { $_ -and $_ -notmatch 'aimed at' }
	Judge 'the keypads grant with the doors open' ( $said -join '; ' )
	foreach ( $door in 0, 1 ) {
		$front = ( Stage "Front( $door )" ) -split ' '
		Stand $EditorPid "$($front[0])f, $($front[1])f, $($front[2])f, $($front[3])f, $($front[4])f, $($front[5])f"
		$aim = Invoke-Addon $EditorPid $aimed
		Judge "keypad $door can be aimed at with the door open" $( if ( $aim -notmatch 'key=(-1|\d)' ) { "no keypad is aimed at: $aim" } )
	}

	Doors $false
	Judge 'shut: nothing moved' ( Stage 'Judge( false )' )
	Cross $EditorPid 0 $false 'the host'
	Show $EditorPid 'door-host-shut'

	$moved = @()
	foreach ( $cycle in 1..20 ) {
		foreach ( $open in $true, $false ) {
			Doors $open
			$wrong = Stage "Judge( $( "$open".ToLowerInvariant() ) )"
			if ( $wrong ) { $moved += "cycle $cycle open=$open`: $wrong" }
		}
	}
	Judge '20 openings: nothing moved or came loose' ( $moved | Select-Object -First 4 | Out-String ).Trim()
	Show $EditorPid 'door-host-after'

	Doors $true
	$script:HarnessEditorId = $EditorPid
	$guest = [int]( & "$root\tools\Join-Guest.ps1" -Window | Select-Object -Last 1 )
	Say "late guest $guest"
	Start-Sleep 5
	Hide-Names
	Show $guest 'door-guest-late-open'
	Compare-Screens 'late joiner, doors open' $guest
	Cross $guest 0 $true 'the late guest'
	Cross $guest 1 $true 'the late guest'
	Doors $false
	Compare-Screens 'doors shut' $guest
	Cross $guest 0 $false 'the guest'
	Show $guest 'door-guest-shut'
	Doors $true
	Cross $guest 0 $true 'the guest'
	Judge 'after the guest: nothing moved' ( Stage 'Judge( true )' )
	Judge 'both weights still hang on their ropes' ( Stage 'Ropes()' )
	# Last, because the loose door is an unfrozen block: a player who runs into it shut pushes it over. Walked through, it would not move.
	Doors $false
	Cross $EditorPid 1 $null 'the host, loose door'
	Judge 'the shut loose door is hit, not walked through' $( if ( ( Stage 'Judge( false )' ) -notmatch 'door105_loose moved' ) { 'it did not move' } )
}
finally {
	$script:HarnessEditorId = $EditorPid
	try { Invoke-Addon $EditorPid 'return BuildkitDoorStage.Clear();' | Out-Null } catch { Say "FAIL | clear | $_" }
	if ( $guest ) { Stop-Process -Id $guest -ErrorAction SilentlyContinue }
	[IO.File]::WriteAllLines( "$out\results.txt", $script:Lines )
}
if ( $script:Lines -match 'FAIL \|' ) { exit 1 }
