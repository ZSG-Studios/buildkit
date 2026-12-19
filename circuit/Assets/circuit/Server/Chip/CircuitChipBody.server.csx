//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// The compile-time state of one body being compiled (the main program, an event or a user
/// function): its block scopes of local variables, how many local slots it needs, what it
/// returns and how many loops and switches enclose the current statement.
/// </summary>
public sealed class CircuitChipBody
{
	readonly List<Dictionary<string, CircuitChipLocal>> scopes = new();

	/// <summary>
	/// A body returning <paramref name="returns"/>; <paramref name="isMain"/> for the main program.
	/// </summary>
	public CircuitChipBody( CircuitChipType returns, bool isMain )
	{
		Returns = returns;
		IsMain = isMain;
		Push();
	}

	/// <summary>
	/// What a return statement must hand back (Void for none).
	/// </summary>
	public CircuitChipType Returns { get; set; }

	/// <summary>
	/// Whether this is the main program (where plain assignments make globals).
	/// </summary>
	public bool IsMain { get; set; }

	/// <summary>
	/// How many local slots a frame for this body needs.
	/// </summary>
	public int Slots { get; set; }

	/// <summary>
	/// The most script calls this body's code nests (see <see cref="CircuitChipCompiler.MaxFrames"/>).
	/// </summary>
	public int MaxFrames { get; set; }

	/// <summary>
	/// How many loops enclose the current statement.
	/// </summary>
	public int Loops { get; set; }

	/// <summary>
	/// How many loops and switches enclose the current statement (where break may go).
	/// </summary>
	public int Breakable { get; set; }

	/// <summary>
	/// Opens a block scope.
	/// </summary>
	public void Push() => scopes.Add( new Dictionary<string, CircuitChipLocal>( StringComparer.Ordinal ) );

	/// <summary>
	/// Closes the innermost block scope.
	/// </summary>
	public void Pop() => scopes.RemoveAt( scopes.Count - 1 );

	/// <summary>
	/// The local variable <paramref name="name"/> visible here, or null.
	/// </summary>
	public CircuitChipLocal Find( string name )
	{
		for ( var i = scopes.Count - 1; i >= 0; i-- )
		{
			if ( scopes[i].TryGetValue( name, out var local ) ) return local;
		}

		return null;
	}

	/// <summary>
	/// Whether the innermost scope already declares <paramref name="name"/>.
	/// </summary>
	public bool DeclaredHere( string name ) => scopes[scopes.Count - 1].ContainsKey( name );

	/// <summary>
	/// Declares a local variable in the innermost scope and gives it a fresh slot.
	/// </summary>
	public CircuitChipLocal Declare( string name, CircuitChipType type )
	{
		var local = new CircuitChipLocal { Slot = Slots++, Type = type };
		scopes[scopes.Count - 1][name] = local;
		return local;
	}
}
