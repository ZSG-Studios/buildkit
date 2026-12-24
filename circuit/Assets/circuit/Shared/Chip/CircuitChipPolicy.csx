/// <summary>A game's rule for who may use Chip.</summary>
public class CircuitChipRule
{
	/// <summary>Null allows; otherwise a refusal reason code.</summary>
	public virtual string Refuses( Connection caller ) => "circuit.refuse.unavailable";
}

/// <summary>
/// Chip's limits: how many chips a player may have, how big a program may be, how much work a
/// chip may do per tick and what its library functions may do to the world. The host reads them
/// for every upload, every execution and every library call. Permissive by default; a host game
/// (DarkRP Next) changes the values on <see cref="Current"/>.
///
/// Work is limited twice, like Expression 2: hard caps (ops per tick, wall-clock time per run)
/// that halt a chip at once, and a soft average per tick whose overrun builds up a debt; a chip whose debt
/// passes the burst allowance halts too. A halted chip shows its error and stops running; the
/// server carries on.
/// </summary>
public sealed class CircuitChipPolicy
{
	static readonly CircuitChipPolicy current = new();

	/// <summary>
	/// The policy every chip is checked against.
	/// </summary>
	public static CircuitChipPolicy Current() => current;

	/// <summary>
	/// The most chips one player may have at once.
	/// </summary>
	public int MaxChipsPerPlayer { get; set; } = 32;

	/// <summary>
	/// The largest program, in characters, counting every included file.
	/// </summary>
	public int MaxSourceChars { get; set; } = 65536;

	/// <summary>
	/// The most files one program may include (directly or through other includes).
	/// </summary>
	public int MaxIncludes { get; set; } = 16;

	/// <summary>
	/// The most ops one chip may spend in one tick (every run in it together). Going over halts
	/// the chip at once. This is the main hard limit: it doesn't depend on how busy the host is.
	/// Scripts run interpreted, about 150-260 ops per millisecond when measured, so the default 1200
	/// is about 5 ms (it was 4000 before the 64-player budgets; a host may raise it).
	/// </summary>
	public int OpsPerTick { get; set; } = 1200;

	/// <summary>
	/// The ops one chip may spend per tick on average. Ticks over this add to the chip's debt.
	/// </summary>
	public int SoftOpsPerTick { get; set; } = 500;

	/// <summary>
	/// How much ops debt a chip may build up before it halts.
	/// </summary>
	public int OpsBurst { get; set; } = 20000;

	/// <summary>
	/// The most wall-clock time, in milliseconds, one run of a chip (its main body or one event)
	/// may take. A backstop for slow library calls, measured per run (several chat messages in one
	/// tick don't add up). The time includes garbage collection and a busy host, so the longest stretch
	/// between two time checks is judged apart: over the limit without it, the run halts at once; over
	/// it only because of that stretch, the run goes on and the third such run halts (see
	/// CircuitChipQuota). The first run of a step always fits the time budgets, so the chip lane can
	/// pass ServerTimePerTickMs by this much plus such a stretch (12 before the 64-player budgets; a
	/// host may raise it).
	/// </summary>
	public float TimePerRunMs { get; set; } = 5;

	/// <summary>
	/// The CPU time, in milliseconds, one chip may use per tick on average (well above what
	/// SoftOpsPerTick takes, so a loaded host doesn't halt well-behaved chips).
	/// </summary>
	public float SoftTimePerTickMs { get; set; } = 8;

	/// <summary>
	/// How much CPU time debt, in milliseconds, a chip may build up before it halts.
	/// </summary>
	public float TimeBurstMs { get; set; } = 1000;

	/// <summary>
	/// The CPU time, in milliseconds, all of one owner's chips together may use for their tick work
	/// (intervals, timers, runOnTick, tick events) and input runs in one tick. Chips get turns one
	/// per owner in rotation; once an owner's time is spent, their other chips wait for the next
	/// tick (their timers run late, not lost), chat lines and input changes wait for their next turn.
	/// Applied as set (not raised to SoftTimePerTickMs). Owners take turns from where the last step
	/// stopped. 0 or less: no limit (8 before the 64-player budgets).
	/// </summary>
	public float OwnerTimePerTickMs { get; set; } = 1;

	/// <summary>
	/// Circuit's chip lane: the CPU time, in milliseconds, all chips on the server together may use
	/// in one fixed step (from one step to the next, so chat and input runs between steps count),
	/// shared out in turns across owners. The first run of a step always fits, so a step spends at
	/// most this plus one run (TimePerRunMs). Part of Buildkit's 8 ms total. Applied as set.
	/// 0 or less: no limit (12 before the 64-player budgets).
	/// </summary>
	public float ServerTimePerTickMs { get; set; } = 2.5f;

	/// <summary>
	/// The CPU time, in milliseconds, all chips' 'removed' events together may use in one fixed step.
	/// A mass removal (a cleanup, a Duplicator undo) runs 'removed' on chips only until this is
	/// spent; the rest of that step's removed chips skip their event. 0 or less: no limit.
	/// </summary>
	public float RemovedEventMsPerTick { get; set; } = 2;

	/// <summary>
	/// How many chat lines from one speaker per second reach chips (runOnChat and chat events).
	/// Lines past it reach no chip, so chatting can't spend other players' chip quotas. 0 or less: no limit.
	/// </summary>
	public int ChatRunsPerSpeakerPerSecond { get; set; } = 2;

	/// <summary>
	/// How many compiled programs the host keeps to reuse, by their exact source (pasting many
	/// copies of one chip compiles it once). 0 or less: no cache.
	/// </summary>
	public int CompileCacheEntries { get; set; } = 64;

	/// <summary>
	/// The most holograms all chips on the server may have together (each is a networked object
	/// on every client). 0 or less: no limit.
	/// </summary>
	public int MaxHologramsTotal { get; set; } = 4096;

	/// <summary>
	/// How many hologram models all chips on the server together may load per tick.
	/// 0 or less: no limit.
	/// </summary>
	public int HologramModelLoadsServerPerTick { get; set; } = 32;

	/// <summary>
	/// How deep user function calls may nest (recursion included). The host's script call depth
	/// limit can stop deeper code first (see CircuitChipRuntime.FrameBudget).
	/// </summary>
	public int MaxCallDepth { get; set; } = 32;

	/// <summary>
	/// The longest string a chip may build, in characters.
	/// </summary>
	public int MaxStringLength { get; set; } = 16384;

	/// <summary>
	/// The most entries one array or table may hold.
	/// </summary>
	public int MaxCollectionItems { get; set; } = 4096;

	/// <summary>
	/// The most data one chip may keep between runs, in cells: one per array or table entry, and
	/// one per string plus one per 16 of its characters. Going over halts the chip. 0 or less
	/// means no limit.
	/// </summary>
	public int MaxChipMemoryCells { get; set; } = 131072;

	/// <summary>
	/// The most named timers one chip may run.
	/// </summary>
	public int MaxTimers { get; set; } = 32;

	/// <summary>
	/// The most holograms one chip may have.
	/// </summary>
	public int MaxHologramsPerChip { get; set; } = 64;

	/// <summary>
	/// The most holograms all of one player's chips may have together.
	/// </summary>
	public int MaxHologramsPerPlayer { get; set; } = 128;

	/// <summary>
	/// The most holograms one chip may create in one tick.
	/// </summary>
	public int HologramCreatesPerTick { get; set; } = 10;

	/// <summary>
	/// The largest hologram scale along any axis.
	/// </summary>
	public float MaxHologramScale { get; set; } = 50;

	/// <summary>
	/// The farthest from its chip a hologram may be put, in units.
	/// </summary>
	public float MaxHologramDistance { get; set; } = 8192;

	/// <summary>
	/// The strongest push applyForce may give, as an acceleration in units per second squared
	/// (the force is this times the body's mass). Bigger forces are cut to it.
	/// </summary>
	public float MaxAcceleration { get; set; } = 10000;

	/// <summary>
	/// The largest radius or box edge a find may search, in units.
	/// </summary>
	public float MaxFindRange { get; set; } = 4096;

	/// <summary>
	/// The most entities one find returns.
	/// </summary>
	public int MaxFindResults { get; set; } = 64;

	/// <summary>
	/// How many finds a chip may run per second (it may save up one second's worth).
	/// </summary>
	public float FindsPerSecond { get; set; } = 10;

	/// <summary>
	/// How many sounds a chip may start per second (it may save up one second's worth).
	/// </summary>
	public float SoundsPerSecond { get; set; } = 4;

	/// <summary>
	/// How many chat lines (print, hint) a chip may send its owner per second (it may save up one second's worth).
	/// </summary>
	public float PrintsPerSecond { get; set; } = 4;

	/// <summary>
	/// The longest line print sends, in characters.
	/// </summary>
	public int MaxPrintLength { get; set; } = 256;

	/// <summary>
	/// Whether holograms may use any model path, not just the built-in shapes.
	/// </summary>
	public bool AllowAnyHologramModel { get; set; } = true;

	/// <summary>
	/// How many models one chip may load per tick for its holograms (models it already used, and
	/// the built-in shapes, are free).
	/// </summary>
	public int HologramModelLoadsPerTick { get; set; } = 4;

	/// <summary>
	/// How many models all of one player's chips together may load per tick for holograms.
	/// </summary>
	public int HologramModelLoadsPerPlayerPerTick { get; set; } = 8;

	/// <summary>
	/// How many compiles (checks, uploads, resets) one player may ask the host for per second.
	/// 0 or less means no limit.
	/// </summary>
	public int CompilesPerSecond { get; set; } = 4;

	/// <summary>
	/// How many upload chunks one player may send per second. 0 or less means no limit.
	/// </summary>
	public int ChunksPerSecond { get; set; } = 24;

	/// <summary>
	/// Whether a chip may hide (hideChat) the chat lines of players other than its owner.
	/// </summary>
	public bool HideOthersChat { get; set; }

	/// <summary>
	/// The size of one upload or download chunk, in characters.
	/// </summary>
	public int ChunkChars { get; set; } = 15000;

	/// <summary>
	/// An extra rule for who may use Chip at all: null to allow everyone, or a function that
	/// returns null to allow a player or a refusal reason code to refuse them.
	/// </summary>
	public System.Func<Connection, string> Allow
	{
		get => Held;
		set
		{
			Held = value;
			installed = value is not null;
			probe = value is null ? null : Probe();
		}
	}

	/// <summary>The same rule as an object, which a script reload keeps. <see cref="Allow"/> overrides it.</summary>
	public CircuitChipRule Rule
	{
		get => HeldRule;
		set
		{
			HeldRule = value;
			ruled = value is not null;
		}
	}

	internal System.Func<Connection, string> Held { get; set; }
	internal CircuitChipRule HeldRule { get; set; }
	System.Func<Connection, string> probe;
	bool installed;
	bool ruled;

	static System.Func<Connection, string> Probe() => caller => "ok";

	/// <summary>
	/// Why <paramref name="caller"/> may not use Chip, or null. A rule that was installed and can no longer
	/// answer refuses everyone.
	/// </summary>
	public string Refusal( Connection caller )
	{
		const string lost = "circuit.refuse.chip_rule_lost";
		try
		{
			if ( installed )
				return Held is null || probe is null || probe( caller ) != "ok" ? lost : Held( caller );
			if ( !ruled ) return null;
			return HeldRule is null ? lost : HeldRule.Refuses( caller );
		}
		catch ( System.Exception ) { return lost; }
	}

	/// <summary>
	/// The most chunks one upload may take at these sizes.
	/// </summary>
	public int MaxChunks => ChunkChars <= 0 ? 0 : (MaxUploadChars + ChunkChars - 1) / ChunkChars;

	/// <summary>
	/// The longest packed upload (the program, its includes and their headers).
	/// </summary>
	public int MaxUploadChars => MaxSourceChars + 4096;

	/// <summary>
	/// Puts every limit back to its default.
	/// </summary>
	public void Reset()
	{
		var fresh = new CircuitChipPolicy();
		MaxChipsPerPlayer = fresh.MaxChipsPerPlayer;
		MaxSourceChars = fresh.MaxSourceChars;
		MaxIncludes = fresh.MaxIncludes;
		OpsPerTick = fresh.OpsPerTick;
		SoftOpsPerTick = fresh.SoftOpsPerTick;
		OpsBurst = fresh.OpsBurst;
		TimePerRunMs = fresh.TimePerRunMs;
		SoftTimePerTickMs = fresh.SoftTimePerTickMs;
		TimeBurstMs = fresh.TimeBurstMs;
		OwnerTimePerTickMs = fresh.OwnerTimePerTickMs;
		ServerTimePerTickMs = fresh.ServerTimePerTickMs;
		RemovedEventMsPerTick = fresh.RemovedEventMsPerTick;
		ChatRunsPerSpeakerPerSecond = fresh.ChatRunsPerSpeakerPerSecond;
		CompileCacheEntries = fresh.CompileCacheEntries;
		MaxHologramsTotal = fresh.MaxHologramsTotal;
		HologramModelLoadsServerPerTick = fresh.HologramModelLoadsServerPerTick;
		MaxCallDepth = fresh.MaxCallDepth;
		MaxStringLength = fresh.MaxStringLength;
		MaxCollectionItems = fresh.MaxCollectionItems;
		MaxChipMemoryCells = fresh.MaxChipMemoryCells;
		MaxTimers = fresh.MaxTimers;
		MaxHologramsPerChip = fresh.MaxHologramsPerChip;
		MaxHologramsPerPlayer = fresh.MaxHologramsPerPlayer;
		HologramCreatesPerTick = fresh.HologramCreatesPerTick;
		MaxHologramScale = fresh.MaxHologramScale;
		MaxHologramDistance = fresh.MaxHologramDistance;
		MaxAcceleration = fresh.MaxAcceleration;
		MaxFindRange = fresh.MaxFindRange;
		MaxFindResults = fresh.MaxFindResults;
		FindsPerSecond = fresh.FindsPerSecond;
		SoundsPerSecond = fresh.SoundsPerSecond;
		PrintsPerSecond = fresh.PrintsPerSecond;
		MaxPrintLength = fresh.MaxPrintLength;
		AllowAnyHologramModel = fresh.AllowAnyHologramModel;
		HologramModelLoadsPerTick = fresh.HologramModelLoadsPerTick;
		HologramModelLoadsPerPlayerPerTick = fresh.HologramModelLoadsPerPlayerPerTick;
		CompilesPerSecond = fresh.CompilesPerSecond;
		ChunksPerSecond = fresh.ChunksPerSecond;
		HideOthersChat = fresh.HideOthersChat;
		ChunkChars = fresh.ChunkChars;
		Allow = null;
		Rule = null;
	}
}
