// For Test-CameraScreens.ps1, on the host and in the joined game: the kind each If carries, and the tone of an
// Automatic wire from it (CircuitWireColour).
var parts = Game.ActiveScene.GetAllComponents<CircuitComponent>().ToArray();
string Read( string label )
{
	var part = parts.FirstOrDefault( x => x.WireLabel == label );
	if ( part is null ) return "missing";
	var kind = part.CarriedKind( "Out" );
	return (kind.HasValue ? kind.Value.ToString() : "none") + "/" + CircuitWireColour.Tone( 0, part, "Out" );
}
return $"passing={Read( "Kind passing" )} empty={Read( "Kind empty" )}";
