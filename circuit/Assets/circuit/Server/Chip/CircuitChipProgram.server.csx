//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A parsed Chip source file: its directives and its statements.
/// </summary>
public sealed class CircuitChipProgram
{
	/// <summary>
	/// The include path of this file ("" for the chip's own source).
	/// </summary>
	public string File { get; set; } = "";

	/// <summary>
	/// The @name, or "".
	/// </summary>
	public string Name { get; set; } = "";

	/// <summary>
	/// The @inputs, in order.
	/// </summary>
	public List<CircuitChipDeclaration> Inputs { get; set; } = new();

	/// <summary>
	/// The @outputs, in order.
	/// </summary>
	public List<CircuitChipDeclaration> Outputs { get; set; } = new();

	/// <summary>
	/// The @persist variables, in order.
	/// </summary>
	public List<CircuitChipDeclaration> Persist { get; set; } = new();

	/// <summary>
	/// Whether every input runs the program when it changes (@trigger all, the default).
	/// </summary>
	public bool TriggerAll { get; set; } = true;

	/// <summary>
	/// With <see cref="TriggerAll"/> off, the inputs that do (@trigger A B); empty for @trigger none.
	/// </summary>
	public HashSet<string> Triggers { get; set; } = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>
	/// @strict: plain global variables keep their values between runs instead of being reset.
	/// </summary>
	public bool Strict { get; set; }

	/// <summary>
	/// The statements.
	/// </summary>
	public CircuitChipNode Root { get; set; }

	/// <summary>
	/// Whether <paramref name="input"/> changing should run the program.
	/// </summary>
	public bool IsTrigger( string input ) => TriggerAll || Triggers.Contains( input );
}
