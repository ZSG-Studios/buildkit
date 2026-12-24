//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A compiled Chip program, ready for a <see cref="CircuitChipRuntime"/>: the main body, the
/// event handlers, the global variables and the declared ports. When <see cref="Ok"/> is false,
/// only <see cref="Diagnostics"/> is meaningful.
/// </summary>
public sealed class CircuitChipCompiled
{
	/// <summary>
	/// A harmless capture created with the compiled callbacks. A missing capture
	/// denotes a program retained from before the guard was installed.
	/// </summary>
	public Func<bool> Current { get; set; }

	public CircuitChipCompiled()
	{
		var live = true;
		Current = () => live;
	}

	/// <summary>
	/// Every problem found. The program only runs when there are none.
	/// </summary>
	public List<CircuitChipDiagnostic> Diagnostics { get; set; } = new();

	/// <summary>
	/// Whether the program compiled cleanly.
	/// </summary>
	public bool Ok => Diagnostics.Count == 0 && Main is not null;

	/// <summary>
	/// The parsed main file (directives).
	/// </summary>
	public CircuitChipProgram Program { get; set; }

	/// <summary>
	/// The main body.
	/// </summary>
	[SkipHotload] public System.Func<CircuitChipFrame, int> Main { get; set; }

	/// <summary>
	/// How many local slots the main body needs.
	/// </summary>
	public int MainSlots { get; set; }

	/// <summary>
	/// The global variables, by slot.
	/// </summary>
	public List<CircuitChipGlobal> Globals { get; set; } = new();

	/// <summary>
	/// How many $X variables there are.
	/// </summary>
	public int DeltaCount { get; set; }

	/// <summary>
	/// How many changed() calls there are (each remembers its last value).
	/// </summary>
	public int SiteCount { get; set; }

	/// <summary>
	/// The event handlers by event name, in declaration order.
	/// </summary>
	public Dictionary<string, List<CircuitChipHandler>> Events { get; set; } = new( StringComparer.Ordinal );

	/// <summary>
	/// The declared ports, as <see cref="CircuitChipPortSpec"/> text.
	/// </summary>
	public string PortSpec { get; set; } = "";

	/// <summary>
	/// The global <paramref name="name"/>, or null.
	/// </summary>
	public CircuitChipGlobal Global( string name ) => Globals.FirstOrDefault( x => x.Name == name );

	/// <summary>
	/// Whether the program handles event <paramref name="name"/>.
	/// </summary>
	public bool Handles( string name ) => Events.ContainsKey( name );
}
