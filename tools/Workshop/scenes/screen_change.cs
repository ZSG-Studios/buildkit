// For Test-CameraScreens.ps1: one change to the camera or the Screen, on the host.
var camera = scene.GetAllComponents<CircuitFeedCamera>().FirstOrDefault( x => x.GameObject.Tags.Has( Mark ) );
var monitor = scene.GetAllComponents<CircuitMonitor>().FirstOrDefault( x => x.GameObject.Tags.Has( Mark ) );
if ( !camera.IsValid() || !monitor.IsValid() ) return "FAILED no camera or Screen";
var guest = Connection.All.FirstOrDefault( x => !x.IsHost );
switch ( "__WHAT__" )
{
	case "move": AimFeed( camera, new Vector3( 100, 110, 10 ) ); break;
	case "aim-ahead": camera.AimOffset = Rotation.Identity; break;
	case "aim-up": camera.AimOffset = Rotation.From( -80, 0, 0 ); break;
	case "aim-down": camera.AimOffset = Rotation.From( 80, 0, 0 ); break;
	case "aim-left": camera.AimOffset = Rotation.From( 0, 90, 0 ); break;
	case "aim-right": camera.AimOffset = Rotation.From( 0, -90, 0 ); break;
	case "aim-behind": camera.AimOffset = Rotation.From( 0, 180, 0 ); break;
	case "camera-off": camera.Off = true; break;
	case "camera-on": camera.Off = false; break;
	case "screen-off": monitor.Off = true; break;
	case "screen-on": monitor.Off = false; break;
	case "camera-to-host": Ownable.Set( camera.GameObject, me ); break;
	case "camera-to-guest": Ownable.Set( camera.GameObject, guest ); break;
	case "camera-gone": camera.GameObject.Destroy(); break;
	default: return "FAILED unknown change";
}
return "ok";
