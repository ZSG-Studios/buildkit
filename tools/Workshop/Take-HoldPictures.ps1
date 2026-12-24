<#
.SYNOPSIS
Pictures of Keys, the Lockpick, the Hackpad and the tablet in hand: every view, movement and body.

.DESCRIPTION
For checking how they are held, not for the Workshop. Needs the Buildkit Play editor open and stopped. A second
local player joins. The host holds each item and is pictured in first person (1p), from outside by itself (3p) and by
the second player (guest): standing, walking, crouched and right after switching from another item. Then standing again
ten draws of the Keys and the gallery's Keys picture. With -Bodies, instead: standing with each other body a Sandbox
avatar can bring: bare, gloves, shortest, tallest and every body skin. Pictures and one sheet per item go to
Exports/Holding.

.PARAMETER Items
Which of keys, lockpick, hackpad, tablet.

.PARAMETER Bodies
The other bodies, as a run of their own.

.PARAMETER NoGuest
Leave the second player out.
#>
param( [string[]] $Items = @( 'keys', 'lockpick', 'hackpad', 'tablet' ), [switch] $NoGuest, [switch] $Bodies )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )
$script:PictureFolder = Join-Path $script:BuildkitRoot 'Exports/Holding'
$script:Guest = 0
$script:BodyList = @()

function Invoke-HoldScene( [string] $Body ) {
	$code = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'common.cs' ) ) + "`n" + $Body
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-hold-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
	return $text
}

# Where the third-person camera stands: ahead and to the right of the right hand, which is what it looks at.
$script:HandCamera = @'
var skin = player.Controller.Renderer;
if ( !skin.TryGetBoneTransform( "hold_R", out var hand ) ) return "FAILED no hold_R on " + skin.Model.Name;
var turn = Rotation.FromYaw( player.Controller.EyeAngles.yaw );
Camera( hand.Position + turn * new Vector3( __FROM__ ), hand.Position, __FOV__ );
// It goes along with a walking player, who would otherwise leave the picture before it is saved.
var follow = scene.Children.First( x => x.Name == "workshop_camera" );
var apart = follow.WorldPosition - player.WorldPosition;
scene.AddHook( GameObjectSystem.Stage.StartUpdate, 10, () => { if ( follow.IsValid() && player.IsValid() ) follow.WorldPosition = player.WorldPosition + apart; }, "Workshop", "Follows the walker" );
return Done();
'@

# The same hand as the second player sees it, drawn in that player's own game. Engine types only.
$script:GuestShot = @'
var scene = Game.ActiveScene;
var other = scene.GetAllComponents<PlayerController>().FirstOrDefault( x => x.IsProxy );
if ( !other.IsValid() || !other.Renderer.IsValid() ) return "no host player here";
if ( !other.Renderer.TryGetBoneTransform( "hold_R", out var hand ) ) return "no hold_R";
var turn = Rotation.FromYaw( other.EyeAngles.yaw );
var go = new GameObject( true, "hold_camera" );
go.WorldPosition = hand.Position + turn * new Vector3( 26, -26, 10 );
go.WorldRotation = Rotation.LookAt( hand.Position - go.WorldPosition );
var camera = go.AddComponent<CameraComponent>();
camera.IsMainCamera = false;
camera.FieldOfView = 55;
camera.ZNear = 1;
var bitmap = new Bitmap( 1920, 1080 );
try
{
	camera.RenderToBitmap( bitmap, false );
	System.IO.File.WriteAllBytes( @"__OUT__", bitmap.ToPng() );
}
finally { bitmap.Dispose(); go.Destroy(); }
return "ok";
'@

function Save-GuestPicture( [string] $Name ) {
	$path = Join-Path $script:PictureFolder "$Name.png"
	Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue
	$code = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-hold-guest-$PID.cs"
	[IO.File]::WriteAllText( $code, $script:GuestShot.Replace( '__OUT__', $path ), [Text.UTF8Encoding]::new( $false ) )
	$editor = $script:HarnessEditorId
	try {
		$script:HarnessEditorId = $script:Guest
		$answer = "$( Invoke-HarnessTool 'run_csharp' @{ path = $code.Replace( '\', '/' ) } )"
	}
	finally { $script:HarnessEditorId = $editor; Remove-Item -LiteralPath $code }
	if ( -not ( Test-Path -LiteralPath $path ) ) { throw "No guest picture: $answer" }
	$script:Taken.Add( $Name )
	Write-Host "  saved $Name"
}

function Save-Views( [string] $Stem, [switch] $Whole ) {
	Save-Picture "${Stem}_1p"
	try {
		Invoke-HoldScene 'player.Controller.ThirdPerson = true; return Done();' | Out-Null
		Start-Sleep -Milliseconds 400
		Invoke-HoldScene $script:HandCamera.Replace( '__FROM__', '26, -26, 10' ).Replace( '__FOV__', '55' ) | Out-Null
		Start-Sleep -Milliseconds 200
		Save-Picture "${Stem}_3p" -Free
		if ( $Whole ) {
			Invoke-HoldScene $script:HandCamera.Replace( '__FROM__', '80, -70, 15' ).Replace( '__FOV__', '60' ) | Out-Null
			Start-Sleep -Milliseconds 200
			Save-Picture "${Stem}_whole" -Free
		}
		if ( $script:Guest ) { Save-GuestPicture "${Stem}_guest" }
	}
	finally { Invoke-HoldScene 'player.Controller.ThirdPerson = false; return Done();' | Out-Null }
}

function Use-Item( [string] $Item ) {
	Invoke-PictureScene 'hold' @{ SLUG = $Item } | Out-Null
}

$script:StartSpot = 'Look( Vector3.Zero, new Vector3( 70, 0, 40 ) ); return Done();'

# Switches to the Keys and names a token with the milliseconds they stayed hidden. "hold_timer" alone means never shown.
$script:TimeKeys = @'
foreach ( var old in scene.Children.Where( x => x.Name.StartsWith( "hold_timer" ) ).ToArray() ) old.DestroyImmediate();
var token = new GameObject( true, "hold_timer" );
var began = Time.NowDouble;
var hidden = false;
scene.AddHook( GameObjectSystem.Stage.StartUpdate, 10, () =>
{
	if ( !token.IsValid() ) return;
	var item = scene.GetAllObjects( false ).FirstOrDefault( x => x.Name == "access_grip_item" && x.GetComponent<ModelRenderer>( true )?.Model?.Name == "access/field/keys.vmdl" );
	if ( !item.IsValid() ) return;
	if ( !item.Enabled ) { hidden = true; return; }
	if ( !hidden && Time.NowDouble - began < 0.5 ) return;
	token.Name = hidden ? "hold_timer_shown_after_" + (int)((Time.NowDouble - began) * 1000) + "ms" : "hold_timer_never_seen_hidden";
	token = null;
}, "Workshop", "Times the draw" );
var inventory = player.GetComponent<PlayerInventory>();
var keys = inventory.Weapons.FirstOrDefault( x => x.GameObject.Name.Contains( "keys", StringComparison.OrdinalIgnoreCase ) );
if ( !keys.IsValid() ) return "FAILED no keys";
inventory.SwitchWeapon( keys );
return Done();
'@

# Walks forward until the "workshop_press" token is destroyed, as releasing a pressed key does.
$script:Walk = @'
var token = new GameObject( true, "workshop_press" );
Action walk = () => { if ( token.IsValid() ) Input.AnalogMove = Vector3.Forward; };
scene.AddHook( GameObjectSystem.Stage.StartUpdate, 5, walk, "Workshop", "Walks" );
scene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, 5, walk, "Workshop", "Walks" );
return Done();
'@

$script:Where = 'return (int)player.WorldPosition.x + " " + (int)player.WorldPosition.y;'

function Save-Movements( [string] $Item, [string] $Other ) {
	Use-Item $Item; Start-Sleep -Seconds 2
	Step-Picture "${Item}_stand" { Invoke-HoldScene $script:StartSpot | Out-Null; Use-Item $Item; Start-Sleep -Seconds 2; Save-Views "${Item}_default_stand" -Whole }
	Step-Picture "${Item}_walk" {
		Use-Item $Item; Start-Sleep -Seconds 1
		$from = Invoke-HoldScene $script:Where
		Invoke-HoldScene $script:Walk | Out-Null
		Start-Sleep -Milliseconds 1400
		$a = $from -split ' '; $b = ( Invoke-HoldScene $script:Where ) -split ' '
		$walked = [int] [Math]::Sqrt( [Math]::Pow( [int] $b[0] - [int] $a[0], 2 ) + [Math]::Pow( [int] $b[1] - [int] $a[1], 2 ) )
		Write-Host "  walked $walked units"
		if ( $walked -lt 50 ) { throw "The player only moved $walked units." }		Save-Views "${Item}_default_walk"
	}
	Step-Picture "${Item}_crouch" {
		Invoke-HoldScene $script:StartSpot | Out-Null; Use-Item $Item; Start-Sleep -Seconds 1
		Start-PicturePress 'Duck'
		Start-Sleep -Seconds 2
		Save-Views "${Item}_default_crouch"
	}
	Step-Picture "${Item}_switch" {
		Invoke-HoldScene $script:StartSpot | Out-Null
		Use-Item $Other; Start-Sleep -Seconds 2
		Use-Item $Item; Start-Sleep -Milliseconds 400
		Save-Views "${Item}_default_switch"
	}
}

# Clothing is out of reach of the game's own script engine, so these two run as the editor's C#.
function Invoke-PlainCode( [string] $Code ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-hold-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $Code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-HarnessScript $path ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( -not $text -or $text -like 'FAILED*' ) { throw "No answer or $text" }
	return $text
}

# Body skins and gloves come from the clothing the game has, so a new one is pictured without changing this.
$script:ListBodies = @'
var all = ResourceLibrary.GetAll<Clothing>().ToArray();
var names = new List<string> { "bare||0.5", "short||0", "tall||1" };
var gloves = all.FirstOrDefault( x => x.ResourceName.Contains( "glove", StringComparison.OrdinalIgnoreCase ) );
if ( gloves is not null ) names.Add( "gloves|" + gloves.ResourcePath + "|0.5" );
foreach ( var skin in all.Where( x => x.ReplacesBody && !string.IsNullOrEmpty( x.BodyModel ) ).GroupBy( x => x.BodyModel ).Select( x => x.First() ) )
	names.Add( "skin_" + skin.ResourceName + "|" + skin.ResourcePath + "|0.5" );
return new { text = string.Join( ";", names ) };
'@

$script:Dress = @'
var player = Game.ActiveScene.GetAllComponents<PlayerController>().FirstOrDefault( x => !x.IsProxy );
if ( !player.IsValid() ) return new { text = "FAILED no player" };
var dresser = player.GameObject.Root.GetComponentsInChildren<Dresser>( true ).FirstOrDefault();
if ( !dresser.IsValid() ) return new { text = "FAILED no dresser" };
var clothes = new List<ClothingContainer.ClothingEntry>();
if ( "__PATH__" != "" ) clothes.Add( new ClothingContainer.ClothingEntry( ResourceLibrary.Get<Clothing>( "__PATH__" ) ) );
dresser.Source = Dresser.ClothingSource.Manual;
dresser.Clothing = clothes;
dresser.ApplyHeightScale = true;
dresser.ManualHeight = __HEIGHT__f;
_ = dresser.Apply();
return new { text = "ok" };
'@

Invoke-PictureRun 'hold-pictures' {
	try {
		if ( -not $NoGuest ) {
			# Play may already be hosting, and then it says so instead of starting.
			try { Invoke-HarnessTool 'network_start_hosting' | Out-Null }
			catch { if ( "$_" -notmatch 'Already\s+connected' ) { throw } }
			$script:Guest = [int] ( & ( Join-Path $script:BuildkitRoot 'tools/Join-Guest.ps1' ) | Select-Object -Last 1 )
			Start-Sleep -Seconds 5
		}
		# Before any picture hook exists: a reload would leave each one behind, stale.
		if ( -not $Bodies -and $Items -contains 'keys' ) {
			Step-Picture 'keys_reload' {
				Use-Item 'keys'; Start-Sleep -Seconds 2
				$code = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-hold-reload-$PID.cs"
				[IO.File]::WriteAllText( $code, [IO.File]::ReadAllText( ( Join-Path $script:BuildkitRoot 'tools/ReloadScript.cs' ) ).Replace( '__FILE__', 'access/shared/accessgrip.csx' ).Replace( '__CLASS__', 'AccessGrip' ) )
				try { $answer = "$( Invoke-HarnessTool 'run_csharp' @{ path = $code.Replace( '\', '/' ) } )" }
				finally { Remove-Item -LiteralPath $code }
				if ( $answer -notmatch 'published=True' ) { throw "No reload: $answer" }
				Start-Sleep -Seconds 1
				Save-Picture 'keys_reload_1p'
			}
		}
		foreach ( $item in @( if ( -not $Bodies ) { $Items } ) ) {
			$other = if ( $item -eq 'keys' ) { 'hackpad' } else { 'keys' }
			Save-Movements $item $other
		}
		# A hand that is posed a frame late fails only sometimes, so Keys are drawn over and over.
		if ( -not $Bodies -and $Items -contains 'keys' ) {
			Step-Picture 'keys_draws' {
				Invoke-HoldScene $script:StartSpot | Out-Null
				foreach ( $draw in 1..10 ) {
					Use-Item 'hackpad'; Start-Sleep -Milliseconds 700
					Invoke-HoldScene $script:TimeKeys | Out-Null
					Start-Sleep -Milliseconds 700
					Write-Host "  draw ${draw}: $( Invoke-HoldScene 'return scene.Children.FirstOrDefault( x => x.Name.StartsWith( "hold_timer" ) )?.Name ?? "no timer";' )"
					Save-Picture ( 'keys_draw{0:00}_1p' -f $draw )
				}
			}
		}
		if ( $Bodies ) {
			Step-Picture 'body list' { $script:BodyList = @( ( Invoke-PlainCode $script:ListBodies ) -split ';' ) }
			foreach ( $line in $script:BodyList ) {
				# Not $name: Step-Picture has one of its own.
				$body, $path, $height = $line -split '\|'
				Step-Picture "body $body" {
					Invoke-PlainCode $script:Dress.Replace( '__PATH__', $path ).Replace( '__HEIGHT__', $height ) | Out-Null
					Start-Sleep -Seconds 4
					Invoke-HoldScene 'player.GameObject.Network.Refresh(); return Done();' | Out-Null
					foreach ( $item in $Items ) {
						Invoke-HoldScene $script:StartSpot | Out-Null
						Use-Item $item; Start-Sleep -Seconds 2
						Save-Views "${item}_${body}_stand"
					}
				}
			}
		}
	}
	finally {
		if ( $script:Guest ) {
			Stop-Process -Id $script:Guest -ErrorAction SilentlyContinue
			try { Invoke-HarnessTool 'network_disconnect' | Out-Null } catch { Write-Host "  disconnect: $_" }
		}
	}
}

# One sheet per item: a row per body and movement, the views side by side.
Add-Type -AssemblyName System.Drawing
foreach ( $item in $Items ) {
	$rows = @( $script:Taken | Where-Object { $_ -like "${item}_*" } | Group-Object { $_ -replace '_(1p|3p|whole|guest)$' } )
	if ( -not $rows.Count ) { continue }
	$sheet = [Drawing.Bitmap]::new( 1920, 270 * $rows.Count )
	$draw = [Drawing.Graphics]::FromImage( $sheet )
	$font = [Drawing.Font]::new( 'Segoe UI', 14 )
	for ( $row = 0; $row -lt $rows.Count; $row++ ) {
		$column = 0
		foreach ( $view in '1p', '3p', 'whole', 'guest' ) {
			$path = Join-Path $script:PictureFolder "$( $rows[$row].Name )_$view.png"
			if ( $rows[$row].Group -contains "$( $rows[$row].Name )_$view" ) {
				$image = [Drawing.Image]::FromFile( $path )
				$draw.DrawImage( $image, 480 * $column, 270 * $row, 480, 270 )
				$image.Dispose()
			}
			$column++
		}
		$draw.DrawString( $rows[$row].Name, $font, [Drawing.Brushes]::Yellow, 6, 270 * $row + 4 )
	}
	$sheet.Save( ( Join-Path $script:PictureFolder "sheet_$( if ( $Bodies ) { 'bodies_' } )$item.png" ) )
	$font.Dispose(); $draw.Dispose(); $sheet.Dispose()
}
# The gallery's 01-keys.jpg, staged by the script that owns it. It lands in Exports/Workshop/new.
if ( -not $Bodies -and $Items -contains 'keys' ) {
	& ( Join-Path $PSScriptRoot 'Take-AccessPictures.ps1' ) -Only keys
}
if ( $script:Failed.Count ) { Write-Host "FAILED:`n$( $script:Failed -join "`n" )"; exit 1 }
Write-Host "$( $script:Taken.Count ) pictures in $script:PictureFolder"
