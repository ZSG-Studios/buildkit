// The crate in front of the player is the one being shared. The guest moves its own player and may stand
// anywhere near the start, so the crate and the view go to the side away from it.
var other = Player.FindForConnection( Connection.All.First( x => x != me ) );
if ( !other.IsValid() ) return "FAILED no second player";
var away = -other.WorldPosition.WithZ( 0 );
away = away.Length > 1 ? away.Normal : Vector3.Forward;
var crate = away * 170;
Stand( "models/citizen_props/crate01.vmdl", crate.x, crate.y, Rotation.LookAt( away ).Yaw() + 15 );
Look( Vector3.Zero, crate.WithZ( 20 ) );
return Done();