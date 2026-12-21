/// <summary>Presentation order only. Keep the original ports for readings, picks and links.</summary>
public static class CircuitMotionGroups
{
	static readonly string[] order = new string[]
	{
		"Position", "X", "Y", "Z",
		"Angle", "Pitch", "Yaw", "Roll",
		"Speed", "Velocity"
	};

	public static IReadOnlyList<CircuitPort> Ordered( IReadOnlyList<CircuitPort> outputs )
	{
		if ( outputs is null || outputs.Count != order.Length ) return outputs;
		var rows = new CircuitPort[order.Length];
		foreach ( var port in outputs )
		{
			var index = System.Array.IndexOf( order, port.Id );
			// An unfamiliar layout must still expose every port.
			if ( index < 0 || rows[index] is not null ) return outputs;
			rows[index] = port;
		}
		return rows;
	}

	public static string Heading( string id )
	{
		switch ( id )
		{
			case "Position": return "#circuit.discover.position";
			case "Angle": return "#circuit.discover.rotation";
			case "Speed": return "#circuit.discover.movement";
			default: return null;
		}
	}
}
