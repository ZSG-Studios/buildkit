/// <summary>One colour per wire: its paint, or for Automatic the kind its output carries.</summary>
public static class CircuitWireColourTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		for ( var paint = 1; paint <= 9; paint++ )
		{
			check.Equal( paint, CircuitWireColour.Tone( paint, CircuitType.Number ), $"paint {paint} keeps its tone" );
			check.Equal( CircuitRoute.Colour( paint ), CircuitWireColour.Colour( paint ), $"paint {paint} keeps its colour" );
		}

		var all = new[] { CircuitType.Number, CircuitType.Bool, CircuitType.String, CircuitType.Vector, CircuitType.Angle, CircuitType.Entity, CircuitType.Array, CircuitType.Table };
		foreach ( var kind in all )
		{
			var tone = CircuitWireColour.Tone( 0, kind );
			check.True( tone > 9 && tone < CircuitWireColour.Tones, $"{kind} has a tone of its own" );
			check.Equal( CircuitPortPick.SignalColour( kind ), CircuitWireColour.Colour( tone ), $"Automatic {kind} takes its kind's colour" );
		}
		check.Equal( CircuitWireColour.Neutral, CircuitWireColour.Kind( CircuitType.Number ), "an unwired port is neutral" );

		var rig = new CircuitTestRig();
		try
		{
			var constant = rig.Spawn( "input.constant" );
			var add = rig.Spawn( "gate.add", Vector3.Left * 40f );
			var colours = new List<Color>();
			CircuitWireColour.Wires( add, add.Ports.FindInput( "A" ), colours );
			check.Equal( 0, colours.Count, "an unwired port has no wire colour" );
			check.Equal( CircuitWireColour.Unknown, CircuitWireColour.Tone( 0, constant, "Nope" ), "an unknown output has none" );
			rig.Wire( constant, "Out", add, "A" );
			CircuitWireColour.Wires( add, add.Ports.FindInput( "A" ), colours );
			check.Equal( 1, colours.Count, "one colour for one wire" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
