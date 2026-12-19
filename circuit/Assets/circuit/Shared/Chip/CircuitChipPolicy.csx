/// <summary>
/// Chip's limits: how many chips a player may have, how big a program may be, how much work a
/// chip may do per tick and what its library functions may do to the world. The host reads them
/// for every upload, every execution and every library call. Permissive by default; a host game
/// (DarkRP Next) changes the values on <see cref="Current"/>.
///
/// Work is limited twice, like Expression 2: a hard cap per tick (ops and CPU time) that halts a
/// chip at once, and a soft average per tick whose overrun builds up a debt; a chip whose debt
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
	/// The most ops one chip may spend in one tick. Going over halts the chip at once. Scripts
	/// run interpreted (about 150-200 ops per millisecond when measured), so the CPU time quota
	/// usually bites first.
	/// </summary>
	public int OpsPerTick { get; set; } = 4000;

	/// <summary>
	/// The ops one chip may spend per tick on average. Ticks over this add to the chip's debt.
	/// </summary>
	public int SoftOpsPerTick { get; set; } = 500;

	/// <summary>
	/// How much ops debt a chip may build up before it halts.
	/// </summary>
	public int OpsBurst { get; set; } = 20000;

	/// <summary>
	/// The most CPU time, in milliseconds, one chip may use in one tick. Going over halts it at once.
	/// </summary>
	public float TimePerTickMs { get; set; } = 5;

	/// <summary>
	/// The CPU time, in milliseconds, one chip may use per tick on average.
	/// </summary>
	public float SoftTimePerTickMs { get; set; } = 1;

	/// <summary>
	/// How much CPU time debt, in milliseconds, a chip may build up before it halts.
	/// </summary>
	public float TimeBurstMs { get; set; } = 100;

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
	/// The size of one upload or download chunk, in characters.
	/// </summary>
	public int ChunkChars { get; set; } = 15000;

	/// <summary>
	/// An extra rule for who may use Chip at all: null to allow everyone, or a function that
	/// returns null to allow a player or a refusal reason code to refuse them.
	/// </summary>
	public System.Func<Connection, string> Allow { get; set; }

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
		TimePerTickMs = fresh.TimePerTickMs;
		SoftTimePerTickMs = fresh.SoftTimePerTickMs;
		TimeBurstMs = fresh.TimeBurstMs;
		MaxCallDepth = fresh.MaxCallDepth;
		MaxStringLength = fresh.MaxStringLength;
		MaxCollectionItems = fresh.MaxCollectionItems;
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
		ChunkChars = fresh.ChunkChars;
		Allow = null;
	}
}
