// For Test-CameraScreens.ps1: a table, a camera above it and a Video Screen beside it, both owned by the host or the guest.
foreach ( var old in scene.GetAllObjects( false ).Where( x => x.IsValid() && x.Tags.Has( Mark ) && x.Root == x ).ToArray() )
	if ( old.IsValid() ) old.DestroyImmediate();
var guest = Connection.All.FirstOrDefault( x => !x.IsHost );
var owner = "__OWNER__" == "guest" ? guest : me;
if ( owner is null ) return "FAILED no guest";
Box( "wall", new Vector3( 200, 0, 70 ), new Vector3( 8, 420, 140 ), new Color( 0.6f, 0.64f, 0.7f ) );
Stand( "models/sbox/home/wooden_table_01/wooden_table_01.vmdl", 150, -45, 90 );
Stand( "models/sbox/home/wooden_chair/wooden_chair.vmdl", 112, -45, 0 );
var camera = Part( "display.camera", "Table camera", new Vector3( 196, -5, 98 ), Vector3.Backward );
var monitor = Part( "display.monitor", "Table", new Vector3( 196, 42, 66 ), Vector3.Backward );
if ( camera is null || monitor is null ) return Done();
AimFeed( camera, new Vector3( 140, -48, 18 ) );
Wire( camera, "Camera", monitor, "Camera" );
Ownable.Set( camera.GameObject, owner );
Ownable.Set( monitor.GameObject, owner );
return Done();
