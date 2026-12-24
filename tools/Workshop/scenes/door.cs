// A shipped door in a wall, with Circuit's key lock on it, within the Keys' reach.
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
var fit = CircuitDoorInstall.Hooks().Fit( new CircuitDoorRequest { Caller = me, Target = door, Hardware = "key", Label = "Front door", District = 1 } );
if ( fit is null || !fit.Ok ) problems.Add( "lock: " + fit?.Reason );
return Done();
