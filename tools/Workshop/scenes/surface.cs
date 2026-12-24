// One wooden crate, so the picture before and after differ only by what the Surface tool puts on it.
var crate = Stand( "models/citizen_props/crate01.vmdl", 170, 0, 20 );
crate.Name = "workshop_target";
Stand( "models/sbox/home/wooden_chair/wooden_chair.vmdl", 196, 62, 200 );
// Aimed away: the tool previews its current look on whatever it points at, and that would cover the applied one.
Look( Vector3.Zero, new Vector3( -100, 0, 200 ) );
Camera( new Vector3( 92, 48, 62 ), new Vector3( 170, 2, 20 ), 52 );
return Done();
