//
// Host only. The state of one chip's running program.
//

/// <summary>
/// What a chip's program reads and changes while it runs: its global variables, the flags the
/// clk-style functions read, its timers, quotas, holograms and allowances. Compiled code and
/// library functions get this; <see cref="CircuitChipMachine"/> decides when code runs.
///
/// Any error, error() call or quota breach halts the chip: it shows the reason and stops
/// running until it is reset or given a new program. The host carries on regardless.
/// </summary>
public sealed class CircuitChipRuntime
{
	readonly CircuitChipQuota quota = new();
	readonly Dictionary<string, double> timers = new( StringComparer.Ordinal );
	readonly List<string> printed = new();

	/// <summary>
	/// The state for <paramref name="chip"/>'s program, with room for <paramref name="globals"/>
	/// globals, <paramref name="deltas"/> $X snapshots and <paramref name="sites"/> changed() calls.
	/// </summary>
	public CircuitChipRuntime( CircuitChipComponent chip, int globals, int deltas, int sites )
	{
		Chip = chip;
		Policy = CircuitChipPolicy.Current();
		Globals = new object[globals];
		Previous = new object[deltas];
		Sites = new object[sites];
		SiteSeen = new bool[sites];
		Holograms = new CircuitChipHolograms( chip, Policy );
		Finds = new CircuitChipBudget( Policy.FindsPerSecond );
		Sounds = new CircuitChipBudget( Policy.SoundsPerSecond );
		Prints = new CircuitChipBudget( Policy.PrintsPerSecond );
	}

	/// <summary>
	/// The chip this runs on.
	/// </summary>
	public CircuitChipComponent Chip { get; set; }

	/// <summary>
	/// The limits in force.
	/// </summary>
	public CircuitChipPolicy Policy { get; set; }

	/// <summary>
	/// The global variables, by slot.
	/// </summary>
	public object[] Globals { get; set; }

	/// <summary>
	/// The values $X variables had at the end of the last run.
	/// </summary>
	public object[] Previous { get; set; }

	/// <summary>
	/// The last value each changed() call saw.
	/// </summary>
	public object[] Sites { get; set; }

	/// <summary>
	/// Whether each changed() call has run before.
	/// </summary>
	public bool[] SiteSeen { get; set; }

	/// <summary>
	/// The chip's holograms.
	/// </summary>
	public CircuitChipHolograms Holograms { get; set; }

	/// <summary>
	/// The allowance for find calls.
	/// </summary>
	public CircuitChipBudget Finds { get; set; }

	/// <summary>
	/// The allowance for sounds.
	/// </summary>
	public CircuitChipBudget Sounds { get; set; }

	/// <summary>
	/// The allowance for print and hint lines.
	/// </summary>
	public CircuitChipBudget Prints { get; set; }

	/// <summary>
	/// The work done this tick and the debts.
	/// </summary>
	public CircuitChipQuota Quota => quota;

	/// <summary>
	/// The last lines the chip printed (at most 32), newest last. For tests and diagnostics.
	/// </summary>
	public IReadOnlyList<string> Printed => printed;

	/// <summary>
	/// The length of the last tick in seconds (what tickInterval() gives; -1 before the first tick).
	/// </summary>
	public double TickDelta { get; set; } = -1;

	/// <summary>
	/// The last force or torque the chip applied, after the policy cap. For tests and diagnostics.
	/// </summary>
	public Vector3 LastForce { get; set; }

	/// <summary>
	/// Whether the chip stopped for good (until reset).
	/// </summary>
	public bool Halted { get; set; }

	/// <summary>
	/// Why it stopped.
	/// </summary>
	public string Error { get; set; } = "";

	/// <summary>
	/// The line of the statement running now, for error messages.
	/// </summary>
	public int Line { get; set; }

	/// <summary>
	/// The file of the statement running now ("" for the chip's own source).
	/// </summary>
	public string File { get; set; } = "";

	/// <summary>
	/// How deep user function calls are nested right now.
	/// </summary>
	public int Depth { get; set; }

	/// <summary>
	/// How many script calls the running code nests below the start of this run, as the compiler
	/// counted them (see <see cref="CircuitChipCompiler.MaxFrames"/>).
	/// </summary>
	public int Frames { get; set; }

	/// <summary>
	/// The most nested script calls a run may reach. Script calls only nest 128 deep, a breach
	/// can't be caught, and the host may already be 30 or so deep when a chip runs.
	/// </summary>
	public const int FrameBudget = 86;

	/// <summary>first(): this run is the chip's first.</summary>
	public bool First { get; set; }

	/// <summary>duped(): the chip came from a save or dupe rather than the tool.</summary>
	public bool Duped { get; set; }

	/// <summary>inputClk(): this run was caused by an input change.</summary>
	public bool InputClk { get; set; }

	/// <summary>The input whose change caused this run (~X), or null.</summary>
	public string TriggerInput { get; set; }

	/// <summary>clk(): this run was caused by interval().</summary>
	public bool Clk { get; set; }

	/// <summary>clk(Name): the timer whose end caused this run, or null.</summary>
	public string ClkName { get; set; }

	/// <summary>tickClk(): this run was caused by runOnTick.</summary>
	public bool TickClk { get; set; }

	/// <summary>chatClk(): this run was caused by a chat message.</summary>
	public bool ChatClk { get; set; }

	/// <summary>runOnTick(1): run the main body every tick.</summary>
	public bool RunOnTick { get; set; }

	/// <summary>runOnChat(1): run the main body for every chat message.</summary>
	public bool RunOnChat { get; set; }

	/// <summary>Seconds until interval() runs the main body, or a negative number when none is due.</summary>
	public double IntervalLeft { get; set; } = -1;

	/// <summary>The player who spoke last (lastSpoke()), or null.</summary>
	public GameObject LastSpeaker { get; set; }

	/// <summary>What was said last (lastSaid()).</summary>
	public string LastSaid { get; set; } = "";

	/// <summary>hideChat(1) during a chat run: hide the message.</summary>
	public bool HideChat { get; set; }

	/// <summary>
	/// The seconds left on each named timer.
	/// </summary>
	public Dictionary<string, double> Timers => timers;

	/// <summary>
	/// The player who owns the chip, or null. Only for what needs a real player (owner(), print,
	/// access checks); per-player counts use <see cref="OwnerId"/>.
	/// </summary>
	public Connection Owner => Chip.IsValid() ? CircuitChipSystem.OwnerOf( Chip.GameObject ) : null;

	/// <summary>
	/// The owner id the chip is counted under (CircuitSystem.OwnerOf), Guid.Empty for nobody's.
	/// </summary>
	public Guid OwnerId => Chip.IsValid() ? CircuitSystem.OwnerOf( Chip ) : Guid.Empty;

	/// <summary>
	/// Spends <paramref name="ops"/> of this tick's quota; stops the chip when a hard cap is passed.
	/// </summary>
	public void Spend( int ops )
	{
		OpsSinceMeasure += ops;
		var reason = quota.Spend( ops, Policy );
		if ( reason is not null ) Fail( reason );
	}

	/// <summary>
	/// Spends the ops for building <paramref name="cells"/> cells of data (one op per
	/// <see cref="CircuitChipMemory.CellsPerOp"/>), before the data is built.
	/// </summary>
	public void SpendCells( long cells )
	{
		if ( cells >= CircuitChipMemory.CellsPerOp ) Spend( (int)Math.Min( int.MaxValue, cells / CircuitChipMemory.CellsPerOp ) );
	}

	/// <summary>
	/// Spends the ops for building a string of <paramref name="length"/> characters (one op per
	/// 64), after checking it isn't longer than the policy allows, so nothing too long is built.
	/// </summary>
	public void SpendText( long length )
	{
		if ( length > Policy.MaxStringLength ) Fail( $"String longer than {Policy.MaxStringLength} characters" );
		if ( length >= 64 ) Spend( (int)(length / 64) );
	}

	/// <summary>
	/// Ops spent since the kept memory was last measured (see <see cref="CircuitChipMemory"/>).
	/// </summary>
	public long OpsSinceMeasure { get; set; }

	/// <summary>
	/// The cells the chip kept at the last measure.
	/// </summary>
	public int Memory { get; set; }

	/// <summary>
	/// Stops the current run and halts the chip with <paramref name="reason"/> (and where it happened).
	/// </summary>
	public void Fail( string reason )
	{
		throw new CircuitChipStop { Reason = reason + Where() };
	}

	/// <summary>
	/// " (at line 3)" or " (at lib/x line 3)", or "" outside any statement.
	/// </summary>
	public string Where()
	{
		if ( Line <= 0 ) return "";
		return File.Length > 0 ? $" (at {File} line {Line})" : $" (at line {Line})";
	}

	/// <summary>
	/// Halts the chip: it shows <paramref name="reason"/>, its timers and holograms go, and it
	/// runs no more until reset.
	/// </summary>
	public void Halt( string reason )
	{
		if ( Halted ) return;

		Halted = true;
		Error = string.IsNullOrEmpty( reason ) ? "Halted" : reason;
		timers.Clear();
		IntervalLeft = -1;
		RunOnTick = false;
		RunOnChat = false;
		Holograms.Clear();
		if ( Chip.IsValid() ) Chip.Error = Error;
	}

	/// <summary>
	/// Remembers a printed line (for tests and diagnostics).
	/// </summary>
	public void Remember( string line )
	{
		printed.Add( line );
		if ( printed.Count > 32 ) printed.RemoveAt( 0 );
	}

}
