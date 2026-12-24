<#
Gallery pictures of the Kestrel turret for its Workshop page: shotgun, sniper and RPG on the mount, following a
target and firing. Run in an open Extender test copy:
    $env:BUILDKIT_PICTURE_PID = <pid>; .\tools\Workshop\Take-KestrelWeaponPictures.ps1
Pictures.ps1 picks the test copy's map. Writes workshop/pictures/circuit_turret/gallery/03..07-*.jpg.
07-firing-a..d are four takes of one moment: keep the best.
-Only takes some of them: shotgun, sniper, rpg, target (06 and 07).
#>
param( [ValidateSet( 'shotgun', 'sniper', 'rpg', 'target' )][string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )
Add-Type -AssemblyName System.Drawing

$kestrel = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'Take-KestrelPictures.ps1' ) ).Replace( "`r`n", "`n" )
$place = [regex]::Match( $kestrel, '(?ms)^\$place = @''\n(.*?)\n''@' ).Groups[1].Value
$mount = [regex]::Match( $kestrel, '(?ms)^\$mount = @''\n(.*?)\n''@' ).Groups[1].Value
if ( -not $place -or -not $mount ) { throw 'Take-KestrelPictures.ps1 no longer has the place and mount bodies.' }

function Invoke-Body( [string] $Body ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-picture-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'common.cs' ) ) + "`n" + $Body, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
	return $text
}

function Set-Turret( [string] $Gun ) {
	Invoke-PictureScene 'clear' | Out-Null
	$class = $Gun.Substring( 0, 1 ).ToUpper() + $Gun.Substring( 1 ) + 'Weapon'
	$folder = $Gun.ToLowerInvariant()
	$body = $place
	if ( $Gun -ne 'm4a1' ) { $body = $body.Replace( 'M4a1Weapon', $class ).Replace( 'weapons/m4a1/m4a1.prefab', "weapons/$folder/$folder.prefab" ).Replace( 'no M4A1', "no $Gun" ) }
	Invoke-Body $body | Out-Null; Start-Sleep -Seconds 1
	Invoke-Body $mount | Out-Null; Start-Sleep -Seconds 2
}

$find = @'
var turret = scene.GetAllComponents<KestrelTurret>().FirstOrDefault( x => x.GameObject.Tags.Has( Mark ) );
if ( !turret.IsValid() ) return "FAILED no turret";
var part = turret.GameObject.GetComponent<CircuitComponent>();
CircuitButton Switch( string label ) => scene.GetAllComponents<CircuitButton>().FirstOrDefault( x => x.GameObject.Tags.Has( Mark ) && x.WireLabel == label );

'@
$wires = @'
turret.Configure( 1 );
var b1 = (CircuitButton)Part( "input.button", "Power", new Vector3( 80, 36, 0 ), Vector3.Up );
b1.Toggle = true;
b1.OnValue = 1;
Wire( b1, "Out", part, "Enable" );
var b2 = (CircuitButton)Part( "input.button", "Trigger", new Vector3( 80, -36, 0 ), Vector3.Up );
b2.Toggle = true;
b2.OnValue = 1;
Wire( b2, "Out", part, "Fire" );
var lamp = Part( "display.lamp", "Target locked", new Vector3( 126, 0, 0 ), Vector3.Up );
Wire( part, "Locked", lamp, "On" );
turret.Operate( false, false );
return Done();
'@
# Front, a little to one side, so the name plate and the whole gun show.
$front = @'
Look( new Vector3( -40, 40, 0 ), new Vector3( 90, 0, 8 ) );
var at = turret.WorldTransform;
Camera( at.PointToWorld( new Vector3( 76, 40, 34 ) ), at.PointToWorld( new Vector3( 4, 0, 17 ) ), 52 );
return Done();
'@
# A hostile NPC off to one side, tough enough to stay up while the pictures are taken.
$enemy = @'
player.Health = 100000;
var enemy = GameObject.Clone( "entities/sents/npc/combat_npc.prefab", new CloneConfig { Transform = new Transform( new Vector3( -60, -150, 0 ), Rotation.FromYaw( 45 ) ), StartEnabled = true } );
if ( !enemy.IsValid() ) return "FAILED no NPC prefab";
enemy.Tags.Add( Mark );
enemy.NetworkSpawn();
enemy.GetComponent<Sandbox.Npcs.CombatNpc.CombatNpc>().Health = 100000;
// The player stands behind the camera and looks away, or they and their view model are in the picture.
Look( new Vector3( 300, 90, 0 ), new Vector3( 600, 180, 40 ) );
Camera( new Vector3( 215, 60, 80 ), new Vector3( 30, -55, 12 ), 70 );
return "ok";
'@

Invoke-PictureSession 'kestrel-weapons' {
	$number = 3
	foreach ( $gun in 'shotgun', 'sniper', 'rpg' ) {
		if ( -not $Only -or $gun -in $Only ) { Step-Picture $gun {
			Set-Turret $gun
			Invoke-Body ( $find + $front ) | Out-Null; Start-Sleep -Seconds 1
			Save-Picture ( 'kestrel_{0:D2}-{1}' -f $number, $gun ) -Free
		} }
		$number++
	}
	if ( -not $Only -or 'target' -in $Only ) { Step-Picture 'target' {
		Set-Turret 'm4a1'
		Invoke-Body ( $find + $wires ) | Out-Null; Start-Sleep -Seconds 1
		Invoke-Body ( $find + 'Switch( "Power" ).Push( true ); return "ok";' ) | Out-Null
		Invoke-Body $enemy | Out-Null; Start-Sleep -Seconds 3
		Save-Picture 'kestrel_06-following' -Free
		Invoke-Body ( $find + 'Switch( "Trigger" ).Push( true ); return "ok";' ) | Out-Null
		# The flash lasts a moment, so several are taken.
		foreach ( $take in 'a', 'b', 'c', 'd' ) { Start-Sleep -Milliseconds 170; Save-Picture "kestrel_07-firing-$take" -Free }
		Invoke-Body 'player.Health = 100; return "ok";' | Out-Null
	} }
}

$gallery = Join-Path $script:BuildkitRoot 'workshop/pictures/circuit_turret/gallery'
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$options = [Drawing.Imaging.EncoderParameters]::new( 1 )
$options.Param[0] = [Drawing.Imaging.EncoderParameter]::new( [Drawing.Imaging.Encoder]::Quality, [long] 92 )
foreach ( $name in $script:Taken ) {
	$image = [Drawing.Image]::FromFile( ( Join-Path $script:PictureFolder "$name.png" ) )
	try { $image.Save( ( Join-Path $gallery "$( $name -replace '^kestrel_', '' ).jpg" ), $jpeg, $options ) }
	finally { $image.Dispose() }
}
