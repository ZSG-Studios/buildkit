/// <summary>
/// One input or output on a <see cref="CircuitComponent"/>: its stable id, its kind and the value
/// it holds right now. Inputs hold what their wire last delivered; outputs hold what the
/// component last set.
/// </summary>
public sealed class CircuitPort
{
	readonly string id;
	readonly CircuitType type;
	readonly bool isInput;
	readonly System.Func<SignalOutput> native;

	/// <summary>
	/// Makes a port. Components declare ports through <see cref="CircuitPorts"/>, not this.
	/// </summary>
	public CircuitPort( string id, CircuitType type, bool isInput, System.Func<SignalOutput> native )
	{
		this.id = id;
		this.type = type;
		this.isInput = isInput;
		this.native = native;
		Value = CircuitValue.Default( type );
	}

	/// <summary>
	/// The port's id. Saved in wires, so it never changes once released.
	/// </summary>
	public string Id => id;

	/// <summary>
	/// The kind of value this port carries.
	/// </summary>
	public CircuitType Type => type;

	/// <summary>
	/// True for an input, false for an output.
	/// </summary>
	public bool IsInput => isInput;

	/// <summary>
	/// Outputs only: reads the Sandbox signal output that mirrors this port, so stock inputs
	/// can be wired to it. Null when the port isn't mirrored.
	/// </summary>
	public System.Func<SignalOutput> Native => native;

	/// <summary>
	/// The value the port holds now. Always of <see cref="Type"/>.
	/// </summary>
	public CircuitValue Value { get; set; }

	/// <summary>
	/// "Id (Kind)", for hints.
	/// </summary>
	public string Label => $"{Id} ({Game.Language.GetPhrase( CircuitTypes.Phrase( Type ).TrimStart( '#' ) )})";
}
