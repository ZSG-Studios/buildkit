//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A variable a directive declares (@inputs, @outputs or @persist): its name, its type in the
/// program, and for ports the Circuit kind ("bool" ports are numbers in the program).
/// </summary>
public sealed class CircuitChipDeclaration
{
	/// <summary>
	/// The variable's name.
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// The variable's type in the program.
	/// </summary>
	public CircuitChipType Type { get; set; }

	/// <summary>
	/// The port kind, for inputs and outputs.
	/// </summary>
	public CircuitType Port { get; set; }

	/// <summary>
	/// Where it was declared.
	/// </summary>
	public CircuitChipNode Where { get; set; }
}
