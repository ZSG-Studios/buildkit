// A camera on the wall looks at a table; the monitor beside it shows the picture.
Box( "wall", new Vector3( 200, 0, 70 ), new Vector3( 8, 420, 140 ), new Color( 0.6f, 0.64f, 0.7f ) );
Stand( "models/sbox/home/wooden_table_01/wooden_table_01.vmdl", 150, -45, 90 );
Stand( "models/sbox/home/wooden_chair/wooden_chair.vmdl", 112, -45, 0 );
var camera = Part( "display.camera", "Table camera", new Vector3( 196, -5, 98 ), Vector3.Backward );
var monitor = Part( "display.monitor", "Table", new Vector3( 196, 42, 66 ), Vector3.Backward );
AimFeed( camera, new Vector3( 140, -48, 18 ) );
Wire( camera, "Camera", monitor, "Camera" );
Look( new Vector3( 40, 20, 0 ), new Vector3( 196, 20, 66 ) );
Camera( new Vector3( 48, 34, 74 ), new Vector3( 196, 6, 60 ), 62 );
return Done();
