// For Test-CameraScreens.ps1, on the host and in the joined game: take out the Wire tool.
var player = Player.FindLocalPlayer();
if ( !player.IsValid() ) return "FAILED no player";
player.GetComponent<PlayerInventory>().SetToolMode( "circuit_wire" );
return "ok";
