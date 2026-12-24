<#
.SYNOPSIS
Takes the Kestrel page's two pictures: the nameplate from the front, and the turret with a gun wired to Circuit parts.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped, with the turret project linked into it. Pictures go to
Exports/Workshop/new as kestrel_nameplate and kestrel_wired, and everything is put back as in Take-Pictures.ps1.
Both use the scene's own camera, so no HUD, tooltip or port list is drawn over the model. The nameplate picture is
taken before the wires are made visible, so nothing reaches the model in it.
#>
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

# As Invoke-PictureScene, with the body given here. $turret is the one on the set.
function Invoke-KestrelScene( [string] $Body ) {
	$code = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'common.cs' ) ) + "`n" + $Body
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-picture-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
	return $text
}

# Puts the mount on the floor with its front toward -x, hands the player an M4A1 and stands them in reach.
$place = @'
var turret = GameObject.Clone( "turret/kestrel.prefab", new CloneConfig { Transform = new Transform( new Vector3( 90, 0, 0 ), Rotation.FromYaw( 180 ) ), StartEnabled = true } );
if ( !turret.IsValid() ) return "FAILED no turret prefab";
var model = turret.GetComponent<ModelRenderer>().Model;
turret.WorldPosition = new Vector3( 90, 0, -model.Bounds.Mins.z );
var body = turret.GetComponent<Rigidbody>( true );
if ( body.IsValid() ) body.MotionEnabled = false;
Own( turret );
var inventory = player.GetComponent<PlayerInventory>();
if ( !inventory.Weapons.Any( x => x is M4a1Weapon ) ) inventory.Pickup( "weapons/m4a1/m4a1.prefab", false );
var gun = inventory.Weapons.FirstOrDefault( x => x is M4a1Weapon );
if ( !gun.IsValid() ) return "FAILED no M4A1";
inventory.SwitchWeapon( gun );
Look( new Vector3( 40, 0, 0 ), new Vector3( 90, 0, 8 ) );
return Done();
'@

# The turret's own Use: it mounts the gun the player holds. Signal mode, left safe.
$mount = @'
var turret = scene.GetAllComponents<KestrelTurret>().FirstOrDefault( x => x.GameObject.Tags.Has( Mark ) );
if ( !turret.IsValid() ) return "FAILED no turret";
turret.Operate( false, false );
if ( !turret.IsMounted ) return "FAILED the gun was not mounted";
turret.Gun.GameObject.Tags.Add( Mark );
turret.Configure( 1 );
return Done();
'@

# The Circuit part arrives a moment after the mount.
$ready = @'
var turret = scene.GetAllComponents<KestrelTurret>().FirstOrDefault( x => x.GameObject.Tags.Has( Mark ) );
return turret.IsValid() && turret.GameObject.GetComponent<CircuitComponent>().IsValid() ? "ready" : "waiting";
'@

$wire = @'
var turret = scene.GetAllComponents<KestrelTurret>().First( x => x.GameObject.Tags.Has( Mark ) );
var part = turret.GameObject.GetComponent<CircuitComponent>();
var power = Part( "input.button", "Power", new Vector3( 78, 32, 0 ), Vector3.Up );
var trigger = Part( "input.button", "Trigger", new Vector3( 74, -30, 0 ), Vector3.Up );
var lamp = Part( "display.lamp", "Target locked", new Vector3( 112, -34, 0 ), Vector3.Up );
Wire( power, "Out", part, "Enable" );
Wire( trigger, "Out", part, "Fire" );
Wire( part, "Locked", lamp, "On" );
// The player stands behind the camera and still faces the set, so the nameplate is drawn.
Look( new Vector3( -40, 40, 0 ), new Vector3( 90, 0, 8 ) );
var front = turret.WorldTransform;
Camera( front.PointToWorld( new Vector3( 72, 9, 24 ) ), front.PointToWorld( new Vector3( 4, 0, 15 ) ), 48 );
return Done();
'@

# Cables show without the Wire tool once a wire is set visible.
$cables = @'
var turret = scene.GetAllComponents<KestrelTurret>().First( x => x.GameObject.Tags.Has( Mark ) );
var part = turret.GameObject.GetComponent<CircuitComponent>();
var lamp = scene.GetAllComponents<CircuitComponent>().First( x => x.GameObject.Tags.Has( Mark ) && x.WireLabel == "Target locked" );
if ( !CircuitCableView.SetVisibility( part, "Enable", CircuitCableView.Snapshot( part ), true ) ) problems.Add( "no cable into Enable" );
if ( !CircuitCableView.SetVisibility( part, "Fire", CircuitCableView.Snapshot( part ), true ) ) problems.Add( "no cable into Fire" );
if ( !CircuitCableView.SetVisibility( lamp, "On", CircuitCableView.Snapshot( lamp ), true ) ) problems.Add( "no cable into the lamp" );
Camera( new Vector3( 24, -22, 52 ), new Vector3( 92, 0, 6 ), 66 );
return Done();
'@

Invoke-PictureSession 'workshop-kestrel' {
	Step-Picture 'kestrel' {
		Invoke-KestrelScene $place | Out-Null
		Start-Sleep -Seconds 1
		Invoke-KestrelScene $mount | Out-Null
		for ( $i = 0; $i -lt 20 -and ( Invoke-KestrelScene $ready ) -ne 'ready'; $i++ ) { Start-Sleep -Milliseconds 500 }
		if ( ( Invoke-KestrelScene $ready ) -ne 'ready' ) { throw 'The turret got no Circuit part.' }
		Invoke-KestrelScene $wire | Out-Null
		Start-Sleep -Seconds 2
		Save-Picture 'kestrel_nameplate' -Free
		Invoke-KestrelScene $cables | Out-Null
		Start-Sleep -Seconds 1
		Save-Picture 'kestrel_wired' -Free
	}
}
