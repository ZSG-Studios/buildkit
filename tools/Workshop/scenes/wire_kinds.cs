// For Test-CameraScreens.ps1, on the host: If gates away from the camera, one passing on a text, one without a wire.
if ( "__WHAT__" == "build" )
{
	var source = Part( "input.constant", "Kind source", new Vector3( 40, -400, 30 ), Vector3.Up );
	var passing = Part( "gate.if", "Kind passing", new Vector3( 40, -440, 30 ), Vector3.Up );
	Part( "gate.if", "Kind empty", new Vector3( 40, -480, 30 ), Vector3.Up );
	if ( source is CircuitConstant constant ) constant.Message = "hello";
	Wire( source, "Text", passing, "Else" );
	return Done();
}
var found = scene.GetAllComponents<CircuitComponent>().Where( x => x.GameObject.Tags.Has( Mark ) ).ToArray();
var from = found.OfType<CircuitConstant>().FirstOrDefault( x => x.WireLabel == "Kind source" );
var to = found.FirstOrDefault( x => x.WireLabel == "Kind passing" );
if ( from is null || to is null ) return "FAILED no parts";
CircuitHost.Hooks().Unlink( me, to, "Else" );
if ( "__WHAT__" == "secret" ) from.Secret = true;
Wire( from, "Out", to, "Else" );
return Done();
