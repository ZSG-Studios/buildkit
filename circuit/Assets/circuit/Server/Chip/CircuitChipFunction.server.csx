//
// Host only. Part of the Chip libraries.
//

/// <summary>
/// One library function a chip may call: its name, the receiver type for methods (E:pos()),
/// its parameter and return types, its ops cost and its implementation. Implementations get the
/// chip's runtime and the evaluated arguments, and return the result (or null for void).
/// </summary>
public sealed class CircuitChipFunction
{
	/// <summary>
	/// The function's name.
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// For a method, the receiver's type; Void for a plain function.
	/// </summary>
	public CircuitChipType Receiver { get; set; }

	/// <summary>
	/// The parameter types (not counting the receiver).
	/// </summary>
	public CircuitChipType[] Params { get; set; }

	/// <summary>
	/// Whether any number of arguments of any type may follow <see cref="Params"/>.
	/// </summary>
	public bool Variadic { get; set; }

	/// <summary>
	/// What it returns (Void for nothing).
	/// </summary>
	public CircuitChipType Returns { get; set; }

	/// <summary>
	/// How many ops a call costs.
	/// </summary>
	public int Cost { get; set; } = 1;

	/// <summary>
	/// The library it belongs to, for the function reference.
	/// </summary>
	public string Library { get; set; }

	/// <summary>
	/// The implementation. For methods the receiver is argument 0.
	/// </summary>
	[SkipHotload] public System.Func<CircuitChipRuntime, object[], object> Run { get; set; }

	/// <summary>
	/// How it reads in the reference: "number abs(number)", "number vector:length()".
	/// </summary>
	public string Signature
	{
		get
		{
			var args = string.Join( ", ", Params.Select( x => CircuitChipTypes.Name( x ) ) );
			if ( Variadic ) args = args.Length == 0 ? "..." : args + ", ...";

			var name = Receiver == CircuitChipType.Void ? Name : CircuitChipTypes.Name( Receiver ) + ":" + Name;
			return $"{CircuitChipTypes.Name( Returns )} {name}({args})";
		}
	}

	/// <summary>
	/// Whether the function takes arguments of <paramref name="types"/> (receiver excluded).
	/// </summary>
	public bool Accepts( IReadOnlyList<CircuitChipType> types )
	{
		if ( types.Count < Params.Length || (!Variadic && types.Count != Params.Length) ) return false;

		for ( var i = 0; i < Params.Length; i++ )
		{
			if ( types[i] != Params[i] ) return false;
		}

		return true;
	}
}
