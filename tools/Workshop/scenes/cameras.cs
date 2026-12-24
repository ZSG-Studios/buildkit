// A furnished corner with two cameras, both on the tablet.
var wall = new Color( 0.6f, 0.64f, 0.7f );
Box( "wall_back", new Vector3( 260, 0, 65 ), new Vector3( 8, 400, 130 ), wall );
Box( "wall_side", new Vector3( 60, 200, 65 ), new Vector3( 400, 8, 130 ), wall );
Stand( "models/sbox/home/wooden_table_01/wooden_table_01.vmdl", 190, 70, 90 );
Stand( "models/sbox/home/wooden_chair/wooden_chair.vmdl", 150, 70, 0 );
Stand( "models/sbox/home/sofa/sofa.vmdl", 215, -80, 180 );
Stand( "models/citizen_props/crate01.vmdl", 90, 165, 10 );
var first = Part( "display.camera", "Dining table", new Vector3( 256, 130, 105 ), Vector3.Backward );
var second = Part( "display.camera", "Sofa", new Vector3( 256, 0, 105 ), Vector3.Backward );
AimFeed( first, new Vector3( 160, 70, 20 ) );
AimFeed( second, new Vector3( 190, -90, 15 ) );
Look( Vector3.Zero, new Vector3( 260, 30, 62 ) );
return Done();
