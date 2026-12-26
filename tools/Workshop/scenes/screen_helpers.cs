// For Test-CameraScreens.ps1: wired parts and a lit Pixels screen in front of the camera, a Video Screen beside it.
foreach ( var old in scene.GetAllObjects( false ).Where( x => x.IsValid() && x.Tags.Has( Mark ) && x.Root == x ).ToArray() )
	if ( old.IsValid() ) old.DestroyImmediate();
Box( "wall", new Vector3( 200, 0, 70 ), new Vector3( 8, 420, 140 ), new Color( 0.6f, 0.64f, 0.7f ) );
Box( "bench", new Vector3( 135, -35, 15 ), new Vector3( 40, 80, 30 ), new Color( 0.45f, 0.36f, 0.28f ) );
Box( "panel", new Vector3( 95, -62, 40 ), new Vector3( 8, 70, 80 ), new Color( 0.3f, 0.33f, 0.38f ) );
var camera = Part( "display.camera", "Bench camera", new Vector3( 196, -5, 98 ), Vector3.Backward );
var monitor = Part( "display.monitor", "Bench", new Vector3( 196, 42, 66 ), Vector3.Backward );
var button = Part( "input.button", "Switch", new Vector3( 135, -60, 30 ), Vector3.Up );
var lamp = Part( "display.lamp", "Lamp", new Vector3( 135, -12, 30 ), Vector3.Up );
var ranger = Part( "sensor.ranger", "Range", new Vector3( 125, -36, 30 ), Vector3.Up );
var pixels = Part( "display.digital_screen", "Pixels", new Vector3( 99, -62, 55 ), Vector3.Forward ) as CircuitDigitalScreen;
if ( camera is null || monitor is null || pixels is null ) return Done();
AimFeed( camera, new Vector3( 118, -42, 38 ) );
Wire( camera, "Camera", monitor, "Camera" );
Wire( button, "Out", lamp, "On" );
var cells = new int[16 * 16];
for ( var i = 0; i < cells.Length; i++ ) cells[i] = (i % 16 + i / 16) % 2 == 0 ? 0xFF8000 : 0x0060FF;
pixels.Picture = CircuitDigitalScreen.Encode( cells );
return Done();
