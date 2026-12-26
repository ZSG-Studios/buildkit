/// <summary>
/// Item 107: a wire's marker, sheet row and world line show one colour. An Automatic wire takes the colour
/// of the kind its output carries (user, 2026-12-25, in Fixes.md), a painted one keeps its paint.
/// </summary>
public static class CircuitWireColourPlacesTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		if ( !scene.Camera.IsValid() ) return "A playing camera is required";
		var rig = new CircuitTestRig();
		try
		{
			var origin = scene.Camera.WorldPosition + Vector3.Up * 500;
			var number = CircuitPortPick.SignalColour( CircuitType.Number );
			var text = CircuitPortPick.SignalColour( CircuitType.String );
			check.True( number != text, "a number and a text have colours of their own" );
			One( check, rig, origin, "gate.add", "Out", 0, number, 12301, "an Automatic number wire" );
			One( check, rig, origin + Vector3.Right * 80, "input.constant", "Text", 0, text, 12302, "an Automatic text wire" );
			One( check, rig, origin + Vector3.Right * 160, "gate.add", "Out", 3, CircuitRoute.Colour( 3 ), 12303, "a painted wire" );
		}
		finally { rig.Dispose(); }

		return check.Result();
	}

	// One source into one screen: parallel unpainted wires from one source share a line.
	static void One( CircuitCheck check, CircuitTestRig rig, Vector3 at, string kind, string output, int paint,
		Color expected, int group, string what )
	{
		var source = rig.Spawn( kind, at );
		var target = rig.Spawn( "display.text_screen", at + Vector3.Forward * 60 );
		var result = CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = output, Target = target,
			Input = "Text", Group = group, WirePaint = paint
		} );
		if ( result.Object.IsValid() ) rig.Keep( result.Object );
		check.True( result.Ok, $"{what} links: {result.Reason}" );
		if ( !result.Ok ) return;

		Marker( check, source, source.Ports.FindOutput( output ), expected, what + ", output" );
		Marker( check, target, target.Ports.FindInput( "Text" ), expected, what + ", input" );

		var wires = CircuitWireScene.Ensure( Game.ActiveScene );
		// Parts are looked at a few per frame, so give every one its turn.
		for ( var i = CircuitWireRegistry.State().Ids.Count / 8 + 2; i > 0; i-- ) wires.DrawThin();
		var strand = wires.StrandsOf( target.GameObject ).FirstOrDefault( x => x.Source.Object == source.GameObject );
		check.True( strand is not null, what + " has a line" );
		if ( strand is null ) return;
		var drawn = CircuitWireColour.Colour( strand.Tone );
		check.True( drawn == expected, $"{what}, line: {drawn.Hex}, wanted {expected.Hex}" );
	}

	static void Marker( CircuitCheck check, CircuitComponent part, CircuitPort port, Color expected, string what )
	{
		// The world marker takes the first of these.
		var marker = new List<Color>();
		CircuitWireColour.Wires( part, port, marker );
		check.True( marker.Count == 1 && marker[0] == expected,
			$"{what}, marker: {(marker.Count == 1 ? marker[0].Hex : marker.Count + " colours")}, wanted {expected.Hex}" );

		var row = new Panel();
		try
		{
			CircuitWireToolSheet.PortDots( row, part, port, new List<Color>() );
			var dots = row.Descendants.Where( x => x.HasClass( "wire-dot" ) ).ToList();
			check.True( dots.Count == 1 && expected.Equals( dots[0].Style.BackgroundColor ),
				$"{what}, sheet row: {dots.Count} dots {(dots.Count == 1 ? dots[0].Style.BackgroundColor.ToString() : "")}, wanted {expected.Hex}" );
		}
		finally { row.Delete( true ); }
	}
}
