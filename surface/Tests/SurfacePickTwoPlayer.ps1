# Item 111's play scene: SurfacePickTwoPlayer.ps1, with the Buildkit Play editor free. Not a Test.ps1 suite.
# Terrain, a scene-map face, a model with several materials and a compiled map's ground are picked with the
# real eyedropper click and pasted on crates with the real apply click, by the host and by a guest. A late
# guest joins after that. Pictures go to Exports/TwoPlayerSurface. Look at every one of them: each crate
# wears what was picked, in all three games, and host-wall / guest-wall show the message about the map.
#
# The late guest builds its terrain after joining, because this scene's terrain is made here and is not
# part of a map; its looks are redrawn by hand. In a real map the terrain is loaded before the props.
#
# DEDICATED SERVER (not run by this script; it has no textures and no run_csharp): host the play project
# with sbox-server.exe on a map with terrain, join, pick a terrain layer and paste it on a prop. Right:
# no refusal, no error in the server's console, and a second player who joins sees the look.
param( [string] $Map = 'facepunch.flatgrass' )
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. "$root\tools\Engine.ps1"
$env:FACEPUNCH_ENGINE = Get-MasterEngine
. "$root\tools\Workshop\Pictures.ps1"
$out = "$root\Exports\TwoPlayerSurface"
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter *.png | Remove-Item
$script:PictureFolder = $out
$script:Lines = [Collections.Generic.List[string]]::new()
# One of the game's own, so a guest has its textures too.
$layer = 'materials/sbox/terrain/grass/mossy_grass_01.tmat'

function Say( [string] $Text ) { $line = "$( Get-Date -Format HH:mm:ss ) $Text"; Write-Host $line; $script:Lines.Add( $line ) }
function Judge( [string] $Name, [string] $Wrong ) { Say $( if ( $Wrong ) { "FAIL | $Name | $Wrong" } else { "PASS | $Name" } ) }

# Editor code, outside the script whitelist: builds what scripts may not.
function Invoke-Editor( [int] $On, [string] $Body ) {
	$script:HarnessEditorId = $On
	$file = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-surface-' + [guid]::NewGuid().ToString('N') + '.cs' )
	[IO.File]::WriteAllText( $file, $Body, [Text.UTF8Encoding]::new( $false ) )
	try { return ( Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace('\','/') } | Out-String ).Trim().Trim( '"' ) }
	finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
}
# Script code, as the game runs it, with the Workshop scenes' helpers in front.
function Invoke-Game( [int] $On, [string] $Body ) {
	$code = [IO.File]::ReadAllText( "$root\tools\Workshop\common.cs" ) + "`n" + $Body
	return Invoke-Editor $On ( 'return Game.Scripting.Run<string>( @"' + "`n" + $code.Replace( '"', '""' ) + "`n" + '" );' )
}
function Press( [int] $On, [string] $Key ) {
	$script:HarnessEditorId = $On
	Start-PicturePress $Key -Tap
	Start-Sleep -Milliseconds 1500
}
function Picture( [int] $On, [string] $Name ) {
	$script:HarnessEditorId = $On
	try { Save-Picture $Name -Free } catch { Say "FAIL | picture $Name | $_" }
}

# The same stage in one game. Only its map is networked, so each game builds its own of the rest.
$build = @"
var scene = Game.ActiveScene;
using var scope = scene.Push();
foreach ( var old in scene.Children.Where( x => x.Name.StartsWith( "surface111_" ) && !x.Name.StartsWith( "surface111_crate" ) && (Networking.IsHost || x.Name != "surface111_map") ).ToArray() ) old.DestroyImmediate();
GameObject Make( string name, Vector3 at ) { var go = new GameObject( false, name ); go.NetworkMode = NetworkMode.Never; go.WorldPosition = at; return go; }

var found = ResourceLibrary.Get<TerrainMaterial>( "$layer" );
if ( found is null ) return "the game's terrain layer did not load";
var storage = new TerrainStorage();
storage.SetResolution( 256 );
storage.TerrainSize = 256;
storage.TerrainHeight = 100;
storage.Materials.Add( found );
var ground = Make( "surface111_terrain", new Vector3( -100, 150, 2 ) );
ground.AddComponent<Terrain>().Storage = storage;
ground.Enabled = true;

var mesh = new PolygonMesh();
var corners = mesh.AddVertices( new Vector3( 200, 100, 10 ), new Vector3( 200, 40, 10 ), new Vector3( 200, 40, 100 ), new Vector3( 200, 100, 100 ) );
mesh.SetFaceMaterial( mesh.AddFace( corners ), Material.Load( "materials/dev/reflectivity_30.vmat" ) );
var face = Make( "surface111_face", Vector3.Zero );
face.AddComponent<MeshComponent>().Mesh = mesh;
face.Enabled = true;

var model = Make( "surface111_model", new Vector3( 170, -80, 0 ) );
model.Tags.Add( "world" );
var shape = Model.Load( "models/citizen/citizen.vmdl" );
model.AddComponent<ModelRenderer>().Model = shape;
model.AddComponent<ModelCollider>().Model = shape;
model.Enabled = true;

// A guest's own MapInstance stays empty: the engine takes a map's contents from the host there.
if ( !Networking.IsHost ) return scene.Children.Any( x => x.Name == "surface111_map" ) ? "" : "the host's map did not arrive";
var map = Make( "surface111_map", new Vector3( 0, 0, -6000 ) );
map.NetworkMode = NetworkMode.Snapshot;
map.AddComponent<MapInstance>().MapName = "$Map";
map.Enabled = true;
return "";
"@

# The crates the looks go on, made by the host for everyone.
$crates = @'
for ( var i = 0; i < 4; i++ )
{
	var crate = Stand( "models/citizen_props/crate01.vmdl", -150, -90 + i * 60, 20 );
	crate.Name = "surface111_crate" + i;
	if ( !crate.Network.Active ) crate.NetworkSpawn( true, null );
}
return Done();
'@

# Aims the eyedropper at one source. "ground" is the compiled map's floor, far below the stage.
function Aim( [int] $On, [string] $At ) {
	$body = switch ( $At ) {
		'terrain' { 'Look( Vector3.Zero, new Vector3( 30, 230, 2 ) ); return "";' }
		'face' { 'Look( Vector3.Zero, new Vector3( 200, 70, 55 ) ); return "";' }
		'model' { 'Look( new Vector3( 80, -80, 0 ), new Vector3( 170, -80, 45 ) ); return "";' }
		'ground' { @'
var hit = scene.Trace.Ray( new Vector3( 0, 0, -5000 ), new Vector3( 0, 0, -9000 ) ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
if ( !hit.Hit || hit.Collider is MeshComponent ) return "no compiled map's floor under the stage: the map has not loaded";
// A step to stand on: without it the second player fell through the map before the click.
if ( !scene.Children.Any( x => x.Name == "surface111_step" ) )
{
	var step = new GameObject( true, "surface111_step" );
	step.NetworkMode = NetworkMode.Never;
	step.WorldPosition = hit.HitPosition + Vector3.Up;
	var box = step.AddComponent<BoxCollider>();
	box.Static = true;
	box.Scale = new Vector3( 40, 40, 2 );
}
Look( hit.HitPosition + Vector3.Up * 4, hit.HitPosition + new Vector3( 60, 0, 0 ) );
return "";
'@ }
	}
	$wrong = Invoke-Game $On $body
	if ( $wrong ) { Judge "aim at $At" $wrong }
	Start-Sleep -Milliseconds 700
}
function Picked( [int] $On ) { Invoke-Game $On 'return (HeldTool() as SurfaceTool)?.MaterialPath ?? "no tool";' }
function Expected( [int] $On, [string] $At ) {
	switch ( $At ) {
		'terrain' { return $layer }
		'face' { return 'materials/dev/reflectivity_30.vmat' }
		'model' { return Invoke-Game $On 'return Model.Load( "models/citizen/citizen.vmdl" ).Materials[0].ResourcePath;' }
	}
}
# Picks a source with the eyedropper click and puts it on a crate with the apply click.
function Copy-Surface( [int] $On, [string] $Who, [string] $At, [int] $Crate, [switch] $Refused ) {
	Aim $On $At
	Press $On 'attack2'
	$got = Picked $On
	$want = Expected $On $At
	Judge "$Who picks the $At" $( if ( $got -ne $want ) { "picked '$got', not '$want'" } )
	$y = -90 + $Crate * 60
	Invoke-Game $On "Look( new Vector3( -60, $y, 0 ), new Vector3( -150, $y, 20 ) ); return `"`";" | Out-Null
	Start-Sleep -Milliseconds 700
	Press $On 'attack1'
	Start-Sleep -Milliseconds 1200
	$worn = Invoke-Game $script:HostEditor "return scene.Children.First( x => x.Name == `"surface111_crate$Crate`" ).GetComponent<SurfaceState>()?.Look ?? `"`";"
	if ( $Refused ) { Judge "$Who may not paint the host's crate $Crate" $( if ( $worn ) { "it wears $worn" } ) }
	else { Judge "$Who puts the $At on crate $Crate" $( if ( $worn -notlike "*$want*" ) { "it wears '$worn', not '$want'" } ) }
}
# Every game reads the same material on each pasted crate.
function Compare-Crates( [int] $On, [string] $Who ) {
	$read = 'return string.Join( "|", Enumerable.Range( 0, 4 ).Select( i => scene.Children.FirstOrDefault( x => x.Name == "surface111_crate" + i )?.GetComponent<SurfaceState>()?.Look ?? "" ) );'
	$a = Invoke-Game $script:HostEditor $read
	$b = Invoke-Game $On $read
	Judge "$Who sees the host's looks" $( if ( $a -ne $b -or $a -notmatch 'mossy_grass_01' ) { "host: $a  ||  $Who`: $b" } )
}
function Show( [int] $On, [string] $Name ) {
	Invoke-Game $On 'Camera( new Vector3( 10, 0, 90 ), new Vector3( -150, 0, 20 ), 80 ); return "";' | Out-Null
	Start-Sleep -Milliseconds 500
	Picture $On $Name
}
function Wall( [int] $On, [string] $Who ) {
	# The long way down can take more than one move: go on when the player really looks at the floor.
	foreach ( $try in 1..4 ) {
		Aim $On 'ground'
		$seen = Invoke-Game $On 'var eye = player.EyeTransform; var to = player.Controller.EyeAngles.Forward; var seen = scene.Trace.Ray( eye.Position, eye.Position + to * 400 ).IgnoreGameObjectHierarchy( player.GameObject ).Run(); var step = scene.Children.FirstOrDefault( x => x.Name == "surface111_step" ); string Down( float x ) { var t = scene.Trace.Ray( new Vector3( x, 0, -5000 ), new Vector3( x, 0, -9000 ) ).IgnoreGameObjectHierarchy( player.GameObject ).IgnoreGameObjectHierarchy( step ).Run(); return t.Hit ? $"{t.HitPosition.z:0} {t.GameObject?.Name}" : "nothing"; } return seen.Hit ? "" : $"looks at nothing: player {player.WorldPosition}, eyes {eye.Position}, looking {to}, below 0: {Down( 0 )}, below 60: {Down( 60 )}, below 300: {Down( 300 )}, speed {player.GetComponent<Rigidbody>()?.Velocity}";'
		if ( -not $seen ) { break }
		Say "try $try`: $seen"
	}
	if ( $seen ) {
		$maps = 'var all = ""; foreach ( var m in scene.GetAllComponents<MapInstance>() ) { var solid = m.GameObject.GetComponentsInChildren<Collider>( true ).ToArray(); all += $"{m.GameObject.Name}: {m.MapName} loaded {m.IsLoaded}, active {m.Active}, at {m.WorldPosition}, {m.GameObject.GetAllObjects( false ).Count()} objects, {solid.Length} colliders, {solid.Count( x => x.Active )} on | "; } return all;'
		foreach ( $game in $script:HostEditor, $On ) { Say "maps in game $game`: $( Invoke-Game $game $maps )" }
	}
	Judge "$Who looks at the map floor" $seen
	$before = Picked $On
	Press $On 'attack2'
	Judge "$Who`: the map floor changes nothing" $( if ( ( Picked $On ) -ne $before ) { "picked $( Picked $On )" } )
	$said = Invoke-Game $On 'return string.Join( " ", Notices.Current?.Panel?.Descendants.OfType<Sandbox.UI.Label>().Select( x => x.Text ) ?? Enumerable.Empty<string>() );'
	Judge "$Who is told why" $( if ( $said -notmatch 'wall textures|surface\.pick\.world' ) { "the notices say: $said" } )
	$script:HarnessEditorId = $On
	try { Save-Picture "$Who-wall" } catch { Say "FAIL | picture $Who-wall | $_" }
}

$guest = 0
$late = 0
try {
	Invoke-PictureSession 'surface-pick' {
		$script:HostEditor = $script:HarnessEditorId
		Use-PictureTool 'surface'
		Start-Sleep -Seconds 3
		for ( $i = 0; $i -lt 30; $i++ ) { $built = Invoke-Editor $script:HostEditor $build; if ( $built -notmatch 'did not load' ) { break }; Start-Sleep 1 }
		Judge 'the host builds the stage' $built
		Judge 'the crates are there' $( $made = Invoke-Game $script:HostEditor $crates; if ( $made -ne 'ok' ) { $made } )
		Start-Sleep -Seconds 8

		try {
			$script:HarnessEditorId = $script:HostEditor
			if ( -not ( Invoke-HarnessTool 'network_status' | ConvertFrom-Json ).IsActive ) { Invoke-HarnessTool 'network_start_hosting' | Out-Null }
			$guest = [int]( & "$root\tools\Join-Guest.ps1" -Window | Select-Object -Last 1 )
			Start-Sleep 5
			Judge 'the guest builds the stage' ( Invoke-Editor $guest $build )
			$script:HarnessEditorId = $guest
			Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
			Invoke-Game $guest 'player.GetComponent<PlayerInventory>().SetToolMode( "surface" ); return "";' | Out-Null
			Start-Sleep -Seconds 8

			Copy-Surface $script:HostEditor 'host' 'terrain' 0
			Copy-Surface $script:HostEditor 'host' 'face' 1
			Copy-Surface $script:HostEditor 'host' 'model' 2
			Copy-Surface $guest 'guest' 'terrain' 3 -Refused
			Invoke-Game $script:HostEditor 'Ownable.Set( scene.Children.First( x => x.Name == "surface111_crate3" ), Connection.All.First( x => x != Connection.Local ) ); return "";' | Out-Null
			Start-Sleep 1
			Copy-Surface $guest 'guest' 'terrain' 3
			Show $script:HostEditor 'host-crates'
			Show $guest 'guest-crates'
			Compare-Crates $guest 'guest'
			Wall $script:HostEditor 'host'
			Wall $guest 'guest'

			$script:HarnessEditorId = $script:HostEditor
			$late = [int]( & "$root\tools\Join-Guest.ps1" -Instance 2 -Window | Select-Object -Last 1 )
			Start-Sleep 5
			Judge 'the late guest builds the stage' ( Invoke-Editor $late $build )
			$script:HarnessEditorId = $late
			Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
			Start-Sleep 2
			# A look is only rebuilt when its text changes, so it is cleared and put back.
			Invoke-Game $late 'foreach ( var state in scene.GetAllComponents<SurfaceState>() ) { state.Preview = ""; state.Refresh(); state.Preview = null; state.Refresh(); } return "";' | Out-Null
			Start-Sleep 2
			Compare-Crates $late 'late guest'
			Show $late 'late-crates'
		}
		finally {
			$script:HarnessEditorId = $script:HostEditor
			foreach ( $one in $guest, $late ) { if ( $one ) { Stop-Process -Id $one -ErrorAction SilentlyContinue } }
			Invoke-Game $script:HostEditor 'foreach ( var go in scene.Children.Where( x => x.Name.StartsWith( "surface111_" ) || x.Name.StartsWith( "workshop_" ) ).ToArray() ) go.Destroy(); return "";' | Out-Null
			try { Invoke-HarnessTool 'network_disconnect' | Out-Null } catch { Say "FAIL | disconnect | $_" }
		}
	}
}
finally {
	[IO.File]::WriteAllLines( "$out\results.txt", $script:Lines )
}
if ( $script:Lines -match 'FAIL \|' ) { exit 1 }
