//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// One node of a parsed Chip program. A single class with a <see cref="Kind"/> keeps the tree
/// simple to build and walk; <see cref="CircuitChipNodeKind"/> documents what each kind holds.
/// </summary>
public sealed class CircuitChipNode
{
	/// <summary>
	/// What the node is.
	/// </summary>
	public CircuitChipNodeKind Kind { get; set; }

	/// <summary>
	/// The include path of the file the node is in ("" for the chip's own source).
	/// </summary>
	public string File { get; set; } = "";

	/// <summary>
	/// The 1-based line the node starts on.
	/// </summary>
	public int Line { get; set; }

	/// <summary>
	/// The 1-based column the node starts at.
	/// </summary>
	public int Column { get; set; }

	/// <summary>
	/// A name, a string literal or an include path, by kind.
	/// </summary>
	public string Text { get; set; } = "";

	/// <summary>
	/// A second name (a foreach value variable).
	/// </summary>
	public string Text2 { get; set; } = "";

	/// <summary>
	/// An operator.
	/// </summary>
	public string Op { get; set; } = "";

	/// <summary>
	/// A type name (return type, parameter type, element type), or "" when not given.
	/// </summary>
	public string TypeName { get; set; } = "";

	/// <summary>
	/// A second type name (a foreach value type).
	/// </summary>
	public string TypeName2 { get; set; } = "";

	/// <summary>
	/// A number literal's value.
	/// </summary>
	public double Number { get; set; }

	/// <summary>
	/// The child nodes, as <see cref="CircuitChipNodeKind"/> describes per kind. Entries may be null.
	/// </summary>
	public List<CircuitChipNode> Children { get; set; } = new();

	/// <summary>
	/// A function's or event's parameters (Parameter nodes).
	/// </summary>
	public List<CircuitChipNode> Params { get; set; } = new();

	/// <summary>
	/// Child <paramref name="index"/>, or null.
	/// </summary>
	public CircuitChipNode Child( int index ) => index >= 0 && index < Children.Count ? Children[index] : null;

	/// <summary>
	/// A node of <paramref name="kind"/> at <paramref name="token"/>'s position.
	/// </summary>
	public static CircuitChipNode At( CircuitChipNodeKind kind, CircuitChipToken token, string file )
	{
		return new CircuitChipNode { Kind = kind, Line = token?.Line ?? 0, Column = token?.Column ?? 0, File = file ?? "" };
	}
}
