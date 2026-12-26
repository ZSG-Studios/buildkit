// For Test-CameraScreens.ps1, on the host and in the joined game: stand in front of the Screen and face it.
var player = Player.FindLocalPlayer();
if ( !player.IsValid() ) return "FAILED no player";
var from = new Vector3( 60, __SIDE__, player.WorldPosition.z );
var eye = player.EyeTransform.Position.z - player.WorldPosition.z;
player.WorldPosition = from;
player.Controller.EyeAngles = Rotation.LookAt( new Vector3( 196, 30, 66 ) - from.WithZ( from.z + eye ) ).Angles();
return "ok";
