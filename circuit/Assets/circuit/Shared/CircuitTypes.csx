/// <summary>
/// Rules about <see cref="CircuitType"/>: which kinds can be wired together, which also travel as
/// stock Sandbox signals, and what each kind is called.
/// </summary>
public static class CircuitTypes
{
	/// <summary>
	/// Whether an output of kind <paramref name="output"/> can feed an input of kind <paramref name="input"/>.
	/// <see cref="CircuitValue.To"/> does the conversion. Refused is only what has no sensible reading:
	/// nothing but an object names an object, a text is no place or heading, and a table is only on, off or text.
	/// </summary>
	public static bool Compatible( CircuitType output, CircuitType input )
	{
		if ( output == input || input == CircuitType.Bool || input == CircuitType.String ) return true;
		if ( output == CircuitType.Table || input == CircuitType.Table ) return false;
		// A list gives its first entry, and a single value makes a list of one.
		if ( output == CircuitType.Array || input == CircuitType.Array ) return true;
		if ( input == CircuitType.Number ) return true;
		if ( input == CircuitType.Entity ) return false;

		return output != CircuitType.String;
	}

	/// <summary>Why this pair is refused, naming what would fit, or null when it connects.</summary>
	public static string Refusal( CircuitType output, CircuitType input )
	{
		if ( Compatible( output, input ) ) return null;
		if ( output == CircuitType.Table ) return "circuit.refuse.table_gives";
		if ( input == CircuitType.Table ) return "circuit.refuse.needs_table";
		return input == CircuitType.Entity ? "circuit.refuse.needs_object" : "circuit.refuse.needs_place";
	}

	/// <summary>
	/// The strict rule: the same kind, or Number and Bool. For whatever wires by itself, such as
	/// matching names and door fittings, so nothing surprising is connected.
	/// </summary>
	public static bool Exact( CircuitType output, CircuitType input ) =>
		output == input || IsNative( output ) && IsNative( input );

	/// <summary>
	/// Whether ports of this kind are also real Sandbox signal ports (Number and Bool), so stock
	/// buttons, seats, thrusters, lights, wheels and motors can wire to them.
	/// </summary>
	public static bool IsNative( CircuitType type ) => type == CircuitType.Number || type == CircuitType.Bool;

	/// <summary>
	/// The phrase that names a kind, for hints and readouts.
	/// </summary>
	public static string Phrase( CircuitType type )
	{
		switch ( type )
		{
			case CircuitType.Number: return "#circuit.type.number";
			case CircuitType.Bool: return "#circuit.type.bool";
			case CircuitType.String: return "#circuit.type.string";
			case CircuitType.Vector: return "#circuit.type.vector";
			case CircuitType.Angle: return "#circuit.type.angle";
			case CircuitType.Entity: return "#circuit.type.entity";
			case CircuitType.Array: return "#circuit.type.array";
			default: return "#circuit.type.table";
		}
	}
}
