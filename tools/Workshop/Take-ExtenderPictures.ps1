<#
.SYNOPSIS
Takes the three screenshots of the Sandbox Extender's public page (Docs/Workshop/Extender.md) at 1920x1080.

.DESCRIPTION
Needs the Extender editor open and stopped (tools/Extender-Editor.ps1 Open), with no Buildkit addon in
extender/Assets: close the editor and run extender/Link-Addons.ps1 -CodeOnly first. Pictures go to
Exports/Workshop/new:
  extender_start       the start in a map: the grass beside the platform and a small build of stock props, sunlit
  extender_spawn_menu  the spawn menu, which holds no Buildkit tool, with the Mounts group folded so that the
                       picture does not show which games are installed
  extender_addon       a small addon using what only the Extender offers: meshes made from code, noise and a notice
Afterwards Play is stopped and the view size and view mode are as they were. Look at every picture before using it.

.PARAMETER Only
Take only these, for a redo after a fix: start, menu, addon.
#>
param( [ValidateSet( 'start', 'menu', 'addon' )][string[]] $Only = @( 'start', 'menu', 'addon' ) )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

$assets = Join-Path $script:BuildkitRoot 'extender/Assets'
$present = @( 'access', 'align', 'blueprint', 'circuit', 'safeguard', 'sign', 'stack', 'turret', 'entity/circuit', 'surface/Shared' |
	Where-Object { Test-Path -LiteralPath ( Join-Path $assets $_ ) } )
if ( $present.Count ) {
	throw "The Extender holds Buildkit addons, which must not be in these pictures: $( $present -join ', ' ). Close its editor and run extender/Link-Addons.ps1 -CodeOnly."
}

$project = Join-Path $script:BuildkitRoot 'extender\sandbox_extender.sbproj'
$editors = @( Get-CimInstance Win32_Process -Filter "Name = 'sbox-dev.exe'" |
	Where-Object { $_.CommandLine.Replace( '/', '\' ).IndexOf( $project, [StringComparison]::OrdinalIgnoreCase ) -ge 0 } )
if ( $editors.Count -ne 1 ) { throw "Expected one Extender editor, found $( $editors.Count ). Run tools/Extender-Editor.ps1 Open." }
$script:HarnessEditorId = $editors[0].ProcessId

# Runs a body in the editor, or with -Game in the game's own script context.
function Invoke-Body( [string] $Body, [switch] $Game ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-extender-picture-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $Body, [Text.UTF8Encoding]::new( $false ) )
	try {
		if ( $Game ) { return "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
		return ( Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } ).Trim()
	}
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
}

# The spawn menu is opened with its own key, sent through the engine's input router, so the desktop stays the user's.
function Set-SpawnMenu( [bool] $Open ) {
	for ( $i = 0; $i -lt 3; $i++ ) {
		if ( ( Invoke-Body 'return SpawnMenuHost.IsOpen ? "open" : "shut";' -Game ) -eq $( if ( $Open ) { 'open' } else { 'shut' } ) ) { return }
		Invoke-Body @'
var statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var key = typeof( Sandbox.Input ).Assembly.GetType( "Sandbox.Engine.InputRouter" ).GetMethods( statics ).First( x => x.Name == "OnKey" && x.GetParameters().Length == 4 );
void Send( bool down ) => key.Invoke( null, new object[] { "KEY_Q", "KEY_Q", down, false }.Select( ( x, i ) => key.GetParameters()[i].ParameterType.IsEnum
	? Enum.Parse( key.GetParameters()[i].ParameterType, (string)x ) : x ).ToArray() );
Send( true );
await Task.Delay( 200 );
Send( false );
await Task.Delay( 600 );
return "ok";
'@ | Out-Null
	}
	throw "The spawn menu did not $( if ( $Open ) { 'open' } else { 'close' } )."
}

function Save-ExtenderPicture( [string] $Name ) {
	$named = Invoke-Body @'
var real = AppDomain.CurrentDomain.GetData( "buildkit.workshop.names" ) as HashSet<string>;
if ( real is null ) return "Account names are not hidden.";
var panels = Game.ActiveScene.GetAllComponents<ScreenPanel>().Select( x => x.GetPanel() ).Where( x => x is not null );
foreach ( var label in panels.SelectMany( x => x.Descendants ).OfType<Sandbox.UI.Label>() )
	if ( label.IsVisible && label.Text is { } text && real.Any( name => text.Contains( name, StringComparison.OrdinalIgnoreCase ) ) )
		return "An account name is on screen.";
return "clean";
'@
	if ( $named -notmatch '^"?clean"?$' ) { throw $named }
	$path = Join-Path $script:PictureFolder "$Name.png"
	if ( Test-Path -LiteralPath $path ) { Remove-Item -LiteralPath $path }
	$reply = Invoke-HarnessTool 'camera_screenshot' @{ width = 1920; height = 1080; includeUi = $true }
	$file = [regex]::Match( $reply, '[A-Za-z]:\\[^\r\n]*?\.png' ).Value
	if ( -not $file -or -not ( Test-Path -LiteralPath $file ) ) { throw "No picture: $reply" }
	Copy-Item -LiteralPath $file -Destination $path
	$bytes = [IO.File]::ReadAllBytes( $path )
	$width = $bytes[18] * 256 + $bytes[19]
	$height = $bytes[22] * 256 + $bytes[23]
	if ( $width -ne 1920 -or $height -ne 1080 ) { Remove-Item -LiteralPath $path; throw "Wrong size: ${width}x$height" }
	$script:Taken.Add( $Name )
	Write-Host "  saved $Name"
}

# A hill and a knot made from triangles. It is loaded the way an addon's script is, and calls only the public API.
$land = @'
using Buildkit.Extender;

public static class PictureLand
{
	static GameObject Show( string name, Vector3[] points, int[] indices, Vector3 at, Color tint, Material material = null )
	{
		var go = new GameObject( true, name );
		go.WorldPosition = at;
		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = ProceduralModels.Create( points, indices, material, false );
		renderer.Tint = tint;
		return go;
	}

	static void Grid( List<int> indices, int across, int along )
	{
		for ( var i = 0; i < across; i++ )
			for ( var j = 0; j < along; j++ )
			{
				var a = i * (along + 1) + j;
				var b = a + along + 1;
				indices.AddRange( new[] { a, b, b + 1, a, b + 1, a + 1 } );
			}
	}

	// Speckled greens and straw, close to the ground's own colour.
	static Material Grass()
	{
		const int side = 256;
		var random = new System.Random( 7 );
		var pixels = new byte[side * side * 4];
		for ( var i = 0; i < side * side; i++ )
		{
			var light = 0.8f + (float)random.NextDouble() * 0.4f;
			var straw = random.NextDouble() < 0.12;
			pixels[i * 4] = (byte)((straw ? 150 : 100) * light);
			pixels[i * 4 + 1] = (byte)((straw ? 136 : 110) * light);
			pixels[i * 4 + 2] = (byte)((straw ? 72 : 44) * light);
			pixels[i * 4 + 3] = 255;
		}
		var texture = Texture.Create( side, side ).WithData( pixels ).WithMips().Finish();
		var material = Material.Load( "materials/default.vmat" ).CreateCopy();
		material.Set( "g_tColor", texture );
		return material;
	}

	public static void Build( Vector3 at, Vector3 forward )
	{
		const int size = 64;
		var points = new List<Vector3>();
		var indices = new List<int>();
		for ( var i = 0; i <= size; i++ )
			for ( var j = 0; j <= size; j++ )
			{
				var x = i / (float)size * 2f - 1f;
				var y = j / (float)size * 2f - 1f;
				// Level at the rim and a little under the ground there, so no edge shows.
				var edge = System.MathF.Max( 0f, 1f - x * x - y * y );
				var height = edge * edge * (80f + 300f * Curves.Fractal( 4, i * 0.07f, j * 0.07f ));
				points.Add( new Vector3( x * 420f, y * 420f, height - 4f ) );
			}
		Grid( indices, size, size );
		var middle = at + forward * 800f;
		Show( "picture hill", points.ToArray(), indices.ToArray(), middle, Color.White, Grass() );

		const int rings = 240;
		const int sides = 16;
		var knot = new List<Vector3>();
		var faces = new List<int>();
		Vector3 Path( float t ) => new Vector3( (100f + 40f * System.MathF.Cos( 3f * t )) * System.MathF.Cos( 2f * t ),
			(100f + 40f * System.MathF.Cos( 3f * t )) * System.MathF.Sin( 2f * t ), 45f * System.MathF.Sin( 3f * t ) );
		for ( var i = 0; i <= rings; i++ )
		{
			var t = i / (float)rings * System.MathF.PI * 2f;
			var centre = Path( t );
			var tangent = (Path( t + 0.01f ) - centre).Normal;
			var side = Vector3.Cross( tangent, Vector3.Up ).Normal;
			var lift = Vector3.Cross( side, tangent );
			for ( var j = 0; j <= sides; j++ )
			{
				var turn = j / (float)sides * System.MathF.PI * 2f;
				knot.Add( centre + (side * System.MathF.Cos( turn ) + lift * System.MathF.Sin( turn )) * 18f );
			}
		}
		Grid( faces, rings, sides );
		var ball = Show( "picture knot", knot.ToArray(), faces.ToArray(), middle + Vector3.Up * 390f, new Color( 1f, 0.55f, 0.1f ) );
		ball.WorldRotation = Rotation.LookAt( -forward ) * Rotation.FromPitch( 65f );

		HostNotices.SendAll( "picture", "This hill and knot were built by an addon, from code", 20f );
	}
}
'@

# Puts the player on the grass beside the start platform, facing away from it with the sun over their shoulder, and
# puts the weapon away.
$spot = @'
var player = Player.FindLocalPlayer();
var sun = Game.ActiveScene.GetAllComponents<DirectionalLight>().FirstOrDefault();
var yaw = sun is null ? 0f : sun.WorldRotation.Angles().yaw + 35f;
var from = player.WorldPosition;
var found = false;
for ( var far = 1200f; far <= 6000f && !found; far += 400f )
{
	var above = (from + Rotation.FromYaw( yaw ).Forward * far).WithZ( from.z + 300f );
	var hit = Game.ActiveScene.Trace.Ray( above, above + Vector3.Down * 8000f ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
	if ( !hit.Hit || hit.HitPosition.z > from.z - 20f ) continue;
	// A little further out, so the platform's edge is well behind.
	player.WorldPosition = hit.HitPosition + Rotation.FromYaw( yaw ).Forward * 300f + Vector3.Up * 2f;
	var body = player.GetComponent<Rigidbody>();
	if ( body.IsValid() ) body.Velocity = Vector3.Zero;
	found = true;
}
player.Controller.EyeAngles = new Angles( 8, yaw, 0 );
var inventory = player.GetComponent<PlayerInventory>();
if ( inventory.ActiveWeapon.IsValid() ) inventory.SwitchWeapon( inventory.ActiveWeapon, true );
return found ? "on the grass" : "on the platform";
'@

# A small yard of stock props ahead of the player.
$yard = @'
var player = Player.FindLocalPlayer();
var turn = Rotation.FromYaw( player.Controller.EyeAngles.yaw );
var ground = player.WorldPosition;
var missing = new List<string>();
Model Stock( string name )
{
	var model = Model.Load( $"models/citizen_props/{name}.vmdl" );
	if ( model is null || model.IsError ) { missing.Add( name ); return null; }
	return model;
}
float Tall( string name ) => Stock( name )?.Bounds.Size.z ?? 0f;
void Put( string name, float ahead, float left, float yaw, float up = 0f )
{
	var model = Stock( name );
	if ( model is null ) return;
	var rotation = turn * Rotation.FromYaw( yaw );
	var at = ground + turn.Forward * ahead + turn.Left * left;
	var go = new GameObject( false, "picture yard" );
	go.WorldRotation = rotation;
	go.WorldPosition = at - rotation * model.Bounds.Center.WithZ( 0 ) + Vector3.Up * (up - model.Bounds.Mins.z);
	go.AddComponent<ModelRenderer>().Model = model;
	go.Enabled = true;
}
var crate = Tall( "crate01" );
// Two crate towers with balloons, and a low wall of road dividers between them.
for ( var level = 0; level < 3; level++ ) Put( "crate01", 400, 170, level * 8, level * crate );
for ( var level = 0; level < 2; level++ ) Put( "crate01", 420, -180, -level * 11, level * crate );
Put( "crate01", 380, -235, 20 );
Put( "balloonregular01", 400, 190, 0, crate * 3 + 40 );
Put( "balloonheart01", 400, 150, 0, crate * 3 + 70 );
Put( "balloontall01", 420, -180, 0, crate * 2 + 55 );
for ( var i = -1; i <= 1; i++ ) Put( "concreteroaddivider01", 450, i * 90, 90 );
Put( "chair04blackleather", 300, 60, 200 );
Put( "chair05bluefabric", 300, -70, 160 );
Put( "cardboardbox01", 270, -5, 25 );
Put( "coffeemug01", 270, -5, 0, Tall( "cardboardbox01" ) );
Put( "beachball", 230, 110, 0 );
Put( "oldoven", 390, 70, 180 );
Put( "trashcan01", 340, -150, 0 );
for ( var i = 0; i < 4; i++ ) Put( "roadcone01", 190 + i * 55, -170 - i * 12, 0 );
Put( "wheel01", 250, 190, 70 );
return missing.Count == 0 ? "built" : "missing: " + string.Join( ", ", missing );
'@

# Folds the Mounts heading of the open menu, as a click on it would. The menu forgets it when Play stops.
$fold = @'
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var page = Game.ActiveScene.GetAllComponents<ScreenPanel>().Select( x => x.GetPanel() ).Where( x => x is not null )
	.SelectMany( x => x.Descendants ).FirstOrDefault( x => x.GetType().Name == "PropsPage" );
if ( page is null ) return "no props page";
var header = page.GetType().GetField( "mountHeader", flags )?.GetValue( page );
if ( header is null ) return "folded";
object tree = null;
for ( var type = page.GetType(); type is not null && tree is null; type = type.BaseType )
	tree = type.GetProperty( "Tree", flags | System.Reflection.BindingFlags.DeclaredOnly )?.GetValue( page )
		?? type.GetField( "Tree", flags | System.Reflection.BindingFlags.DeclaredOnly )?.GetValue( page );
var toggle = tree?.GetType().GetMethods( flags ).FirstOrDefault( x => x.Name == "Toggle" && x.GetParameters().Length == 1 );
if ( toggle is null ) return "no way to fold";
toggle.Invoke( tree, new[] { header } );
return "folded";
'@

function Step-Shot( [string] $Name, [scriptblock] $Steps ) {
	Write-Host $Name
	try { & $Steps }
	catch { $script:Failed.Add( "$Name`: $( "$_" -replace '\s+', ' ' )" ); Write-Host "  FAILED $_" }
}

$env:FACEPUNCH_ENGINE = Get-MasterEngine
New-Item -ItemType Directory -Force $script:PictureFolder | Out-Null
$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
if ( $status.IsPlaying ) { throw 'Someone is in Play. Stop it first.' }
if ( $status.SceneHasUnsavedChanges ) { throw 'The open scene has unsaved changes.' }
$view = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).view
$playing = $false
try {
	Invoke-Body 'Editor.EditorUtility.Network.HostPrivacy = Sandbox.Network.LobbyPrivacy.Private; return "private";' | Out-Null
	$playing = $true
	Invoke-HarnessTool 'play_start' | Out-Null
	Wait-HarnessPlay
	Invoke-PictureScript 'view.cs' @{ COMMAND = 'force' } | Out-Null
	Start-Sleep -Seconds 1
	$size = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).size
	if ( $size -ne '1920x1080' ) { throw "The game view is $size, not 1920x1080." }
	Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
	Set-SpawnMenu $false
	$placed = Invoke-Body $spot -Game
	if ( $placed -notmatch 'on the grass' ) { throw "No grass was found beside the platform: $placed" }
	# Hints and first notices have gone by then.
	Start-Sleep -Seconds 12

	if ( 'start' -in $Only ) {
		Step-Shot 'start' {
			try {
				$built = Invoke-Body $yard -Game
				if ( $built -notmatch 'built' ) { throw "The yard was not built: $built" }
				Start-Sleep -Seconds 3
				Save-ExtenderPicture 'extender_start'
			}
			finally { Invoke-Body 'foreach ( var go in Game.ActiveScene.Children.Where( x => x.Name == "picture yard" ).ToArray() ) go.Destroy(); return "cleared";' -Game | Out-Null }
		}
	}
	if ( 'menu' -in $Only ) {
		Step-Shot 'menu' {
			try {
				Set-SpawnMenu $true
				Start-Sleep -Seconds 4
				$folded = Invoke-Body $fold
				if ( $folded -notmatch '^"?folded"?$' ) { throw "The Mounts group is not folded: $folded" }
				Start-Sleep -Seconds 1
				Save-ExtenderPicture 'extender_spawn_menu'
			}
			finally { Set-SpawnMenu $false }
		}
	}
	if ( 'addon' -in $Only ) {
		Step-Shot 'addon' {
			$source = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-extender-land-' + [guid]::NewGuid() + '.txt' )
			[IO.File]::WriteAllText( $source, $land, [Text.UTF8Encoding]::new( $false ) )
			try { $loaded = Invoke-Body "var r = Game.Scripting.LoadFile( `"pictures/PictureLand.server.csx`", System.IO.File.ReadAllText( @`"$source`" ) );`nreturn r.Success ? `"loaded`" : string.Join( `"; `", r.Diagnostics.Select( x => x.ToString() ) );" }
			finally { Remove-Item -LiteralPath $source -ErrorAction SilentlyContinue }
			if ( $loaded -notmatch '^"?loaded"?$' ) { throw "The picture addon did not load: $loaded" }
			Invoke-Body 'var player = Player.FindLocalPlayer(); var flat = Rotation.FromYaw( player.Controller.EyeAngles.yaw ).Forward; PictureLand.Build( player.WorldPosition, flat ); player.Controller.EyeAngles = new Angles( -8, player.Controller.EyeAngles.yaw, 0 ); return "built";' -Game | Out-Null
			Start-Sleep -Seconds 3
			Save-ExtenderPicture 'extender_addon'
		}
	}
}
finally {
	if ( $playing ) {
		$restore = [ordered]@{
			'names' = { Invoke-PictureScript 'names.cs' @{ COMMAND = 'show' } | Out-Null }
			'view size' = { $r = Invoke-PictureScript 'view.cs' @{ COMMAND = 'restore' }; if ( $r.problem ) { throw $r.problem } }
			'Play' = { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 3 }
			'view mode' = {
				$now = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).view
				if ( $view -and $now -ne $view ) { throw "The view was $view and is now $now." }
			}
		}
		foreach ( $what in $restore.Keys ) {
			try { & $restore[$what] } catch { $script:Failed.Add( "Putting back the $what`: $( "$_" -replace '\s+', ' ' )" ) }
		}
	}
}
Write-Host "`n$( $script:Taken.Count ) pictures in $script:PictureFolder"
if ( $script:Failed.Count ) { throw "Not done:`n$( $script:Failed -join "`n" )" }
