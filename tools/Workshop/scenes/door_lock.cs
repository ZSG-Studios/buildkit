// The fitted door has to run a frame before it takes a lock, so this is a call of its own. The Keys then unlock it.
var door = scene.GetAllObjects( true ).FirstOrDefault( x => x.Tags.Has( Mark ) && x.Name == "door_b.vmdl" );
if ( !door.IsValid() ) return "FAILED no door";
return CircuitDoorApi.Locked( door ) || (CircuitDoorApi.Act( door, me, "lock" ) && CircuitDoorApi.Locked( door )) ? "ok" : "FAILED the door did not lock";