// A camera on the wall looks down at a table; the monitor beside it shows the picture. Framed from the real sizes.
var wall = Box( "wall", new Vector3( 200, 0, 70 ), new Vector3( 8, 420, 140 ), new Color( 0.14f, 0.18f, 0.26f ) );
var model = Model.Load( "models/sbox/home/wooden_table_01/wooden_table_01.vmdl" );
var size = model.Bounds.Size;      // turned a quarter, so x runs along the wall
var side = -(size.x * 0.5f + 5f);
var table = Stand( "models/sbox/home/wooden_table_01/wooden_table_01.vmdl", 194f - size.y * 0.5f, side, 90 );
var camera = Part( "display.camera", "Table camera", new Vector3( 196, side, size.z + 17f ), Vector3.Backward );
var monitor = Part( "display.monitor", "Table", new Vector3( 196, 25, MathF.Max( 30f, size.z * 0.75f ) ), Vector3.Backward );
if ( camera is null || monitor is null ) return Done();
AimFeed( camera, new Vector3( 194f - size.y * 0.5f, side, size.z ) );
Wire( camera, "Camera", monitor, "Camera" );

// Everything that has to be in frame, then the nearest view that holds it all.
var all = table.GetBounds().AddBBox( camera.GameObject.GetBounds() ).AddBBox( monitor.GameObject.GetBounds() );
var middle = all.Center;
var back = MathF.Max( all.Size.y * 0.5f / 0.60f, all.Size.z * 0.5f / 0.338f ) * 1.08f;
Look( new Vector3( -60, 0, 0 ), new Vector3( 196, 25, 40 ) );      // behind the picture's camera, still in feed range
Camera( new Vector3( all.Mins.x - back, middle.y, middle.z ), new Vector3( 196, middle.y, middle.z ), 62 );
return Done();
