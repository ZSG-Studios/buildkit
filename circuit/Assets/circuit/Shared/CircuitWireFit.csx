/// <summary>How well an input takes a picked output. In the order the Wire tool lists them.</summary>
public enum CircuitWireFitKind
{
	/// <summary>The same kind, or Number and On/off.</summary>
	Exact,
	/// <summary>The wire converts it.</summary>
	Converted,
	Refused
}

/// <summary>One input of the aimed part, as it would take the picked output.</summary>
public sealed class CircuitWireFitRow
{
	public string Input { get; set; }
	public CircuitWireFitKind Kind { get; set; }

	/// <summary>A phrase key: what the conversion does, or what would fit instead. Null for an exact match.</summary>
	public string Note { get; set; }

	/// <summary>What the output holds, and what the input would read from it. Empty until the host answered.</summary>
	public string Now { get; set; } = "";
	public string Becomes { get; set; } = "";
}

/// <summary>
/// What the Wire tool says about a connection before it is made. The kinds come from
/// <see cref="CircuitTypes"/> and the values from <see cref="CircuitValue.To"/>, the rules the wire itself uses.
/// </summary>
public static class CircuitWireFit
{
	public static CircuitWireFitKind Kind( CircuitPort output, CircuitPort input )
	{
		if ( !CircuitPort.Compatible( output, input ) ) return CircuitWireFitKind.Refused;
		// A port that takes the kind of what arrives converts nothing.
		if ( output.Auto || input.Auto || output.Any || input.Any ) return CircuitWireFitKind.Exact;
		return CircuitTypes.Exact( output.Type, input.Type ) ? CircuitWireFitKind.Exact : CircuitWireFitKind.Converted;
	}

	public static string Note( CircuitPort output, CircuitPort input )
	{
		var kind = Kind( output, input );
		if ( kind == CircuitWireFitKind.Exact ) return null;
		if ( kind == CircuitWireFitKind.Refused ) return CircuitTypes.Refusal( output.Type, input.Type );

		var from = output.Type;
		var found = from == CircuitType.Entity;
		if ( input.Type == CircuitType.Bool ) return found ? "circuit.wire.note.found" : "circuit.wire.note.something";
		if ( input.Type == CircuitType.String ) return found ? "circuit.wire.note.name" : "circuit.wire.note.words";
		if ( input.Type == CircuitType.Array ) return "circuit.wire.note.list";
		if ( from == CircuitType.Array ) return "circuit.wire.note.first";
		if ( input.Type == CircuitType.Number )
			return found ? "circuit.wire.note.found_number" : from == CircuitType.String ? "circuit.wire.note.read_number"
				: from == CircuitType.Angle ? "circuit.wire.note.yaw" : "circuit.wire.note.length";
		if ( input.Type == CircuitType.Vector )
			return found ? "circuit.wire.note.position" : from == CircuitType.Angle ? "circuit.wire.note.forward" : "circuit.wire.note.all_axes";
		return found ? "circuit.wire.note.facing" : from == CircuitType.Vector ? "circuit.wire.note.heading" : "circuit.wire.note.as_yaw";
	}

	/// <summary>The ports of <paramref name="target"/> that face the picked one, exact ones first, then converted,
	/// then refused. <see cref="CircuitWireFitRow.Input"/> is the port id, an output's when an input was picked.</summary>
	public static List<CircuitWireFitRow> Rows( CircuitPort picked, CircuitComponent target )
	{
		var rows = new List<CircuitWireFitRow>();
		if ( picked is null || !target.IsValid() ) return rows;
		foreach ( var port in picked.IsInput ? target.Ports.Outputs : target.Ports.Inputs )
		{
			var output = picked.IsInput ? port : picked;
			var input = picked.IsInput ? picked : port;
			rows.Add( new CircuitWireFitRow { Input = port.Id, Kind = Kind( output, input ), Note = Note( output, input ) } );
		}
		return Ordered( rows );
	}

	// A stable sort: ports keep their order within a kind.
	public static List<CircuitWireFitRow> Ordered( List<CircuitWireFitRow> rows ) => rows.OrderBy( row => (int)row.Kind ).ToList();

	/// <summary>Host only: the value the output holds, then what the input would read, with a secret as stars.</summary>
	public static string[] Preview( CircuitComponent source, CircuitPort output, CircuitComponent target, CircuitPort input )
	{
		if ( output is null || input is null || Kind( output, input ) == CircuitWireFitKind.Refused ) return new[] { "", "" };
		if ( CircuitSecrets.Hidden( source, output ) ) return new[] { CircuitSecrets.Stars, CircuitSecrets.Stars };
		var value = output.Value;
		var becomes = input.Any || input.Auto ? value : value.To( input.Type );
		return new[] { value.ToString(), CircuitSecrets.Hidden( target, input ) ? CircuitSecrets.Stars : becomes.ToString() };
	}
}
