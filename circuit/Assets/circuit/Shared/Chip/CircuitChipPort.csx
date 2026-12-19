/// <summary>
/// One port a chip declares with @inputs or @outputs: its name (also its Circuit port id), its
/// Circuit kind and its direction.
/// </summary>
public sealed class CircuitChipPort
{
	/// <summary>
	/// The port's name, as the program writes it ("A", "Pos").
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// The kind of value the port carries. "bool" ports are Bool here and numbers in the program.
	/// </summary>
	public CircuitType Type { get; set; }

	/// <summary>
	/// True for an input, false for an output.
	/// </summary>
	public bool IsInput { get; set; }

	/// <summary>
	/// Whether the port can also be a stock Sandbox signal (Number and Bool ports).
	/// </summary>
	public bool CanBeNative => Type == CircuitType.Number || Type == CircuitType.Bool;
}
