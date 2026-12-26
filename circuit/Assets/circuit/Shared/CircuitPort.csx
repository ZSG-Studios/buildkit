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

	/// <summary>
	/// A port that keeps the kind of whatever value arrives. Empty, it reads as Number 0.
	/// Unlike <see cref="Auto"/>, it never settles on one kind.
	/// </summary>
	public bool Any { get; set; }

	/// <summary>An optional input that replaces one of the part's settings while it is wired.</summary>
	public bool IsSetting { get; set; }

	/// <summary>What the port holds with nothing wired to it.</summary>
	public CircuitValue Empty => CircuitValue.Default( type );

	public void Bind( CircuitType kind, bool automatic )
	{
		Auto = automatic;
		native = !isInput && (kind == CircuitType.Number || kind == CircuitType.Bool);
		if ( type == kind ) return;
		type = kind;
		Value = CircuitValue.Default( kind );
	}

	public static bool Compatible( CircuitPort output, CircuitPort input ) =>
		output is not null && input is not null && (output.Auto || input.Auto || output.Any || input.Any ||
			CircuitTypes.Compatible( output.Type, input.Type ));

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
	/// The kind of value this port carries. An <see cref="Any"/> port has the kind of its current value.
	/// </summary>
	public CircuitType Type => Any && Value is not null ? Value.Type : type;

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
