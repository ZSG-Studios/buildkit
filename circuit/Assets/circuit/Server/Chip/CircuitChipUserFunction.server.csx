//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A function the program declares. Its signature is known before any body is compiled, so
/// calls may come before the declaration (and recurse); the body is filled in when compiled.
/// </summary>
public sealed class CircuitChipUserFunction
{
	/// <summary>
	/// The function's name.
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// The parameter types, in order.
	/// </summary>
	public CircuitChipType[] Params { get; set; }

	/// <summary>
	/// What it returns.
	/// </summary>
	public CircuitChipType Returns { get; set; }

	/// <summary>
	/// Whether this is a method (function type:name()): its first parameter is This, the value it was called on.
	/// </summary>
	public bool IsMethod { get; set; }

	/// <summary>
	/// The most script calls its body nests.
	/// </summary>
	public int MaxFrames { get; set; }

	/// <summary>
	/// The declaration.
	/// </summary>
	public CircuitChipNode Node { get; set; }

	/// <summary>
	/// The compiled body, or null until compiled.
	/// </summary>
	[SkipHotload] public System.Func<CircuitChipFrame, int> Body { get; set; }

	/// <summary>
	/// How many local slots a call needs (parameters first).
	/// </summary>
	public int Slots { get; set; }

	/// <summary>
	/// "name(nsv)": the name and parameter codes, how overloads are told apart.
	/// </summary>
	public string Key => CircuitChipUserFunction.KeyOf( Name, Params );

	/// <summary>
	/// The key of a function called <paramref name="name"/> taking <paramref name="types"/>.
	/// </summary>
	public static string KeyOf( string name, IEnumerable<CircuitChipType> types )
	{
		return name + "(" + string.Concat( types.Select( x => CircuitChipTypes.Code( x ) ) ) + ")";
	}
}
