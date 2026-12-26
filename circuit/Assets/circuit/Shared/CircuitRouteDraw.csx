/// <summary>One frame, one straight line. Preview and placed wires share the palette: 1 to 9, or any CircuitWireColour tone.</summary>
public static class CircuitWireLine
{
	public static void Draw( Scene scene, Vector3 start, Vector3 end, int tone )
	{
		if ( start == end || !CircuitPlacement.IsFinite( start ) || !CircuitPlacement.IsFinite( end ) ) return;
		scene.DebugOverlay.Line( start, end, CircuitWireColour.Colour( tone ) );
	}
}
