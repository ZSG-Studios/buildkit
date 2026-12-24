// A shipped door with Circuit's keypad, a lamp that lights while it is locked and a sign beside it.
var model = Model.Load( "models/sbox/doors/door_b/door_b.vmdl" );
var size = model.Bounds.Size;
var yaw = size.x > size.y ? 90f : 0f;
var wide = MathF.Max( size.x, size.y );
var wall = new Color( 0.14f, 0.18f, 0.26f );      // dark: a pale wall burns out to white on the flat map
var door = Stand( "models/sbox/doors/door_b/door_b.vmdl", 70, 0, yaw );
Box( "wall_left", new Vector3( 73, wide * 0.5f + 101, 65 ), new Vector3( 8, 200, 130 ), wall );
var right = Box( "wall_right", new Vector3( 73, -wide * 0.5f - 100, 65 ), new Vector3( 8, 200, 130 ), wall );
Box( "wall_top", new Vector3( 73, 0, (size.z + 131) * 0.5f ), new Vector3( 8, wide + 2, 129 - size.z ), wall );
// The player stands far behind the picture's camera, so neither the body nor the tool in hand is in frame.
Look( new Vector3( -320, -24, 0 ), new Vector3( 70, -24, 52 ) );
CircuitLimits.Reset();
var fit = CircuitDoorInstall.Hooks().Fit( new CircuitDoorRequest { Caller = me, Target = door, Hardware = "keypad", Label = "Front door", District = 1 } );
if ( fit is null || !fit.Ok ) return "FAILED keypad: " + fit?.Reason;
var device = door.GetComponent<CircuitDoorDevice>();
if ( !device.IsValid() ) return "FAILED no door device";
var lamp = Part( "display.lamp", "Locked", new Vector3( 69, -wide * 0.5f - 14, 74 ), Vector3.Backward, right );
if ( lamp is CircuitLamp light ) light.Tint = new Color( 1f, 0.22f, 0.12f );
var words = Part( "input.constant", "Sign text", new Vector3( 77, -wide * 0.5f - 30, 40 ), Vector3.Forward, right );
if ( words is CircuitConstant constant ) constant.Message = "STAFF ONLY\nEnter the PIN";
var sign = Part( "display.text_screen", "Door sign", new Vector3( 69, -wide * 0.5f - 34, 52 ), Vector3.Backward, right );
Wire( device, "Locked", lamp, "On" );
Wire( words, "Text", sign, "Text" );
// Close enough to read the keypad, with the lamp and the whole sign in frame.
var back = MathF.Max( 140f, (size.z * 0.5f + 6f) / 0.338f ) / 1.45f;
Camera( new Vector3( 69 - back, -22, size.z * 0.5f + 5 ), new Vector3( 69, -24, size.z * 0.5f ), 62 );
return Done();
