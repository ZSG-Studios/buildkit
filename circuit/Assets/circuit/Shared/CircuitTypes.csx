/// <summary>
/// Rules about <see cref="CircuitType"/>: which kinds can be wired together, which also travel as
/// stock Sandbox signals, and what each kind is called.
/// </summary>
public static class CircuitTypes
{
	/// <summary>
	/// Whether an output of kind <paramref name="output"/> can feed an input of kind <paramref name="input"/>.
	/// The same kind always can, and Number and Bool convert into each other.
	/// </summary>
	public static bool Compatible( CircuitType output, CircuitType input )
	{
		if ( output == input ) return true;

		return IsNative( output ) && IsNative( input );
	}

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
