//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// How a global variable came to be.
/// </summary>
public enum CircuitChipGlobalKind
{
	/// <summary>Assigned somewhere in the program; reset after every run unless @strict.</summary>
	Plain,

	/// <summary>An @inputs port; read-only, refreshed before every run.</summary>
	Input,

	/// <summary>An @outputs port; written to the port after every run, kept between runs.</summary>
	Output,

	/// <summary>An @persist variable; kept between runs.</summary>
	Persist
}

/// <summary>
/// A global variable: its slot in the runtime's globals, its type and kind.
/// </summary>
public sealed class CircuitChipGlobal
{
	/// <summary>
	/// The variable's name.
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// The slot in <see cref="CircuitChipRuntime.Globals"/>.
	/// </summary>
	public int Slot { get; set; }

	/// <summary>
	/// The variable's type.
	/// </summary>
	public CircuitChipType Type { get; set; }

	/// <summary>
	/// Input, output, persist or plain.
	/// </summary>
	public CircuitChipGlobalKind Kind { get; set; }

	/// <summary>
	/// For ports, the Circuit kind (Bool for "bool" ports).
	/// </summary>
	public CircuitType Port { get; set; }

	/// <summary>
	/// For $X: the slot in <see cref="CircuitChipRuntime.Previous"/>, or -1 when $ isn't used on it.
	/// </summary>
	public int DeltaSlot { get; set; } = -1;
}
