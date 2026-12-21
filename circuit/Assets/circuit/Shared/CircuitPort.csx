/// <summary>
/// One input or output on a <see cref="CircuitComponent"/>: its stable id, its kind and the value
/// it holds right now. Inputs hold what their wire last delivered; outputs hold what the
/// component last set.
/// </summary>
public sealed class CircuitPort
{
	readonly string id;
	CircuitType type;
	readonly bool isInput;
	bool native;
	public bool Auto { get; set; }
	public void Bind( CircuitType kind, bool automatic )
	{
		Auto = automatic;
		native = !isInput && (kind == CircuitType.Number || kind == CircuitType.Bool);
		if ( type == kind ) return;
		type = kind;
		Value = CircuitValue.Default( kind );
	}

	public static bool Compatible( CircuitPort output, CircuitPort input ) =>
		output is not null && input is not null && (output.Auto || input.Auto
			? output.Auto != input.Auto : CircuitTypes.Compatible( output.Type, input.Type ));

	/// <summary>
	/// Makes a port. Components declare ports through <see cref="CircuitPorts"/>, not this.
	/// </summary>
	public CircuitPort( string id, CircuitType type, bool isInput, bool native )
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
	/// Outputs only: whether a Sandbox signal output mirrors this port, so stock inputs can be
	/// wired to it. The component returns that output from <c>NativeOutput</c>.
	/// </summary>
	public bool Native => native;

	/// <summary>
	/// The value the port holds now. Always of <see cref="Type"/>.
	/// </summary>
	public CircuitValue Value { get; set; }

	/// <summary>
	/// "Id (Kind)", for hints.
	/// </summary>
	public string Label => $"{Id} ({Type})";
}
