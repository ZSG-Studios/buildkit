// The crate in front of the player is the one being shared.
Stand( "models/citizen_props/crate01.vmdl", 170, 0, 15 );
var other = Player.FindForConnection( Connection.All.First( x => x != me ) );
if ( !other.IsValid() ) return "FAILED no second player";
Look( Vector3.Zero, new Vector3( 170, 0, 20 ) );
return Done();
