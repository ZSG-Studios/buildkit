<#
.SYNOPSIS
Takes Access's Workshop pictures of Keys, the Lockpick and the Hackpad in use, at 1920x1080.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Each picture has a shipped door with Circuit's lock on it. A hold is
refused when it is not running as the picture is saved, and Keys and the refusal check what the door did. Everything is
put back as in Take-Pictures.ps1. Pictures go to Exports/Workshop/new as access_keys_lock.png, access_lockpick_use.png,
access_hackpad_use.png, access_refused.png and access_lockpick_hold.png. Look at each before use.

.PARAMETER Only
Take only these: keys, lockpick, hackpad, refused, pose.
#>
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

# The scene of scenes/door.cs with the lock chosen and then locked. Run like a scenes/*.cs body, behind common.cs.
$script:LockedDoor = @'
var model = Model.Load( "models/sbox/doors/door_b/door_b.vmdl" );
var size = model.Bounds.Size;
var yaw = size.x > size.y ? 90f : 0f;
var wide = MathF.Max( size.x, size.y );
var wall = new Color( 0.62f, 0.66f, 0.68f );
var door = Stand( "models/sbox/doors/door_b/door_b.vmdl", 70, 0, yaw );
Box( "wall_left", new Vector3( 73, wide * 0.5f + 101, 65 ), new Vector3( 8, 200, 130 ), wall );
Box( "wall_right", new Vector3( 73, -wide * 0.5f - 101, 65 ), new Vector3( 8, 200, 130 ), wall );
Box( "wall_top", new Vector3( 73, 0, (size.z + 131) * 0.5f ), new Vector3( 8, wide + 2, 129 - size.z ), wall );
Look( Vector3.Zero, new Vector3( 70, 0, 50 ) );
CircuitLimits.Reset();
var fit = CircuitDoorInstall.Hooks().Fit( new CircuitDoorRequest { Caller = me, Target = door, Hardware = "__HARDWARE__", Label = "Front door", District = 1 } );
if ( fit is null || !fit.Ok ) problems.Add( "lock: " + fit?.Reason );
return Done();
'@

# Locked in a later call: the fitted door has to run a frame before it takes a lock.
$script:LockDoor = @'
var door = scene.GetAllObjects( true ).FirstOrDefault( x => x.Tags.Has( Mark ) && x.Name == "door_b.vmdl" );
if ( !door.IsValid() ) return "FAILED no door";
if ( CircuitDoorApi.Locked( door ) || (CircuitDoorApi.Act( door, me, "lock" ) && CircuitDoorApi.Locked( door )) ) return "ok";
return $"FAILED the door did not lock (supported {CircuitDoorApi.Supported( door )}, allowed {CircuitDoorApi.Allowed( door, me, "lock" )}, open {CircuitDoorApi.Open( door )})";
'@

# "holding" while the door is still locked and the tool's meter is up.
$script:StillHolding = @'
var door = scene.GetAllObjects( true ).FirstOrDefault( x => x.Tags.Has( Mark ) && x.Name == "door_b.vmdl" );
var meter = scene.GetAllComponents<ScreenPanel>().SelectMany( x => x.GetPanel().Descendants ).OfType<AccessDisplay>().FirstOrDefault();
if ( !door.IsValid() || !CircuitDoorApi.Locked( door ) ) return "the door is no longer locked";
if ( meter is null ) meter = Notices.Current?.Panel?.Parent?.Descendants.OfType<AccessDisplay>().FirstOrDefault();
return meter is not null && !meter.Retired && meter.MeterVisible() ? "holding" : "no meter on screen";
'@

# Invoke-PictureScene for a body held here instead of in scenes/.
function Invoke-AccessScene( [string] $Body ) {
	$code = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'common.cs' ) ) + "`n" + $Body
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-picture-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
	return $text
}

# Holds primary fire on the locked door and saves the picture part of the way through the hold.
function Save-HoldPicture( [string] $Tool, [string] $Hardware, [double] $Seconds ) {
	Invoke-AccessScene $script:LockedDoor.Replace( '__HARDWARE__', $Hardware ) | Out-Null
	Start-Sleep -Seconds 1
	Invoke-AccessScene $script:LockDoor | Out-Null
	Invoke-PictureScene 'hold' @{ SLUG = $Tool } | Out-Null
	Start-Sleep -Seconds 3
	Start-PicturePress 'attack1'
	Start-Sleep -Milliseconds ( [int]( $Seconds * 1000 ) )
	$name = "access_${Tool}_use"
	Save-Picture $name
	$state = Invoke-AccessScene $script:StillHolding
	if ( $state -ne 'holding' ) {
		Remove-Item -LiteralPath ( Join-Path $script:PictureFolder "$name.png" )
		$script:Taken.Remove( $name ) | Out-Null
		throw "The hold was not running when the picture was saved: $state."
	}
}

# True or False: whether the door of the set is locked.
$script:IsLocked = @'
var door = scene.GetAllObjects( true ).FirstOrDefault( x => x.Tags.Has( Mark ) && x.Name == "door_b.vmdl" );
if ( !door.IsValid() ) return "FAILED no door";
return CircuitDoorApi.Locked( door ).ToString();
'@

# A fitted lock can start locked, and locking it again is refused.
$script:UnlockDoor = @'
var door = scene.GetAllObjects( true ).FirstOrDefault( x => x.Tags.Has( Mark ) && x.Name == "door_b.vmdl" );
if ( !door.IsValid() ) return "FAILED no door";
if ( !CircuitDoorApi.Locked( door ) || (CircuitDoorApi.Act( door, me, "unlock" ) && !CircuitDoorApi.Locked( door )) ) return "ok";
return "FAILED the door did not unlock";
'@

# One tap of primary fire, saved while the notice it raises is up. The door must end as named.
function Save-TapPicture( [string] $Name, [string] $Tool, [string] $Hardware, [bool] $Locked, [string] $Ends ) {
	Invoke-AccessScene $script:LockedDoor.Replace( '__HARDWARE__', $Hardware ) | Out-Null
	Start-Sleep -Seconds 1
	Invoke-AccessScene $( if ( $Locked ) { $script:LockDoor } else { $script:UnlockDoor } ) | Out-Null
	Invoke-PictureScene 'hold' @{ SLUG = $Tool } | Out-Null
	Start-Sleep -Seconds 3
	Wait-PictureNotices
	Start-PicturePress 'attack1' -Tap
	Save-Picture $Name -AfterPress
	$state = Invoke-AccessScene $script:IsLocked
	if ( $state -ne $Ends ) {
		Remove-Item -LiteralPath ( Join-Path $script:PictureFolder "$Name.png" )
		$script:Taken.Remove( $Name ) | Out-Null
		throw "The door ended locked=$state."
	}
}

# The player from outside, with the Lockpick in hand at the door.
function Save-PosePicture {
	Invoke-AccessScene $script:LockedDoor.Replace( '__HARDWARE__', 'key' ) | Out-Null
	Start-Sleep -Seconds 1
	Invoke-AccessScene $script:LockDoor | Out-Null
	Invoke-PictureScene 'hold' @{ SLUG = 'lockpick' } | Out-Null
	try {
		Invoke-AccessScene 'player.Controller.ThirdPerson = true; Camera( new Vector3( -5, -85, 62 ), new Vector3( 30, 0, 45 ), 55 ); return Done();' | Out-Null
		Start-Sleep -Seconds 3
		Save-Picture 'access_lockpick_hold' -Free
	}
	finally { Invoke-AccessScene 'player.Controller.ThirdPerson = false; return Done();' | Out-Null }
}

# The Lockpick's hold is 3 seconds and the Hackpad's 5; the press itself starts half a second after it is set.
$sets = [ordered]@{
	keys = { Save-TapPicture 'access_keys_lock' 'keys' 'key' $false 'True' }
	lockpick = { Save-HoldPicture 'lockpick' 'key' 1.5 }
	hackpad = { Save-HoldPicture 'hackpad' 'smart' 3 }
	# The Hackpad cannot read a mechanical lock, so the game refuses and says so.
	refused = { Save-TapPicture 'access_refused' 'hackpad' 'key' $true 'True' }
	pose = { Save-PosePicture }
}
$unknown = @( $Only | Where-Object { $_ -and -not $sets.Contains( $_ ) } )
if ( $unknown.Count ) { throw "Unknown set: $( $unknown -join ', ' )" }

Invoke-PictureSession 'workshop-access' {
	foreach ( $name in $sets.PSBase.Keys ) {
		if ( -not $Only -or $name -in $Only ) { Step-Picture $name $sets[$name] }
	}
}
