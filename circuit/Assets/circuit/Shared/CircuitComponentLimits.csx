/// <summary>
/// The caps on what Circuit components may do to the world: how hard they push, how far they
/// see, how heavy they make things and how loud they are. The host's CircuitPolicy holds the
/// values in force (<c>CircuitPolicy.Current().Components</c>); components read them through
/// <see cref="CircuitHost.Limits"/>, and every client value is clamped to them before use.
/// </summary>
public sealed class CircuitComponentLimits
{
	/// <summary>
	/// The strongest push a forcer, thruster or hoverball may give, as an acceleration in units
	/// per second squared (the force is this times the pushed body's mass). Gravity is about 800.
	/// </summary>
	public float MaxAcceleration { get; set; } = 10000;

	/// <summary>
	/// The farthest a ranger, forcer, target finder or socket may reach, in units.
	/// </summary>
	public float MaxRange { get; set; } = 4096;

	/// <summary>
	/// The lightest mass a weight may set, in kilograms.
	/// </summary>
	public float MinMass { get; set; } = 0.1f;

	/// <summary>
	/// The heaviest mass a weight may set, in kilograms.
	/// </summary>
	public float MaxMass { get; set; } = 50000;

	/// <summary>
	/// The fastest a hoverball's target height may climb or sink, in units per second.
	/// </summary>
	public float MaxHoverSpeed { get; set; } = 1000;

	/// <summary>
	/// How far from its camera controller a view may be put, in units.
	/// </summary>
	public float MaxCameraDistance { get; set; } = 4096;

	/// <summary>
	/// How many sounds one sound emitter may start per second.
	/// </summary>
	public int SoundsPerSecond { get; set; } = 4;

	/// <summary>
	/// How many sounds all of one player's sound emitters together may start per second.
	/// 0 or less: no limit.
	/// </summary>
	public int SoundsPerPlayerPerSecond { get; set; } = 20;

	/// <summary>
	/// How many times per second a target finder looks for targets (each look is a physics query
	/// over its whole range). 0 or less: every tick.
	/// </summary>
	public int FinderScansPerSecond { get; set; } = 10;

	/// <summary>
	/// The farthest a target finder looks, in units (each look gathers every collider in its
	/// sphere, so a big sphere on a busy map is costly). 0 or less: MaxRange.
	/// </summary>
	public float FinderMaxRange { get; set; } = 2048;
	public bool AllowHiddenPlayers { get; set; }
	public bool AllowHiddenProps { get; set; }

	/// <summary>
	/// How many times per second a ranger traces its beam; its outputs keep the last trace in
	/// between. 0 or less: every tick.
	/// </summary>
	public int RangerTracesPerSecond { get; set; } = 20;

	/// <summary>
	/// How many times per second an empty data socket looks for a plug. 0 or less: every tick.
	/// </summary>
	public int SocketScansPerSecond { get; set; } = 4;

	/// <summary>
	/// How many physics queries (ranger and forcer traces, target finder looks, chip finds) the
	/// whole server's Circuit components and chips may run in one tick. A sensor refused this tick
	/// keeps its last outputs (a chip find gets an empty array). 0 or less: no limit.
	/// </summary>
	public int PhysicsQueriesPerTick { get; set; } = 512;

	/// <summary>
	/// How many physics queries one owner's components and chips together may run in one tick.
	/// 0 or less: no limit.
	/// </summary>
	public int PhysicsQueriesPerOwnerPerTick { get; set; } = 64;

	/// <summary>
	/// How many sounds all Circuit sound emitters and chips on the server together may start per
	/// second (each is sent to every client). 0 or less: no limit.
	/// </summary>
	public int SoundsPerSecondTotal { get; set; } = 200;

	/// <summary>
	/// How many times per second one screen (text, console or digital) may send what it shows to
	/// clients; changes in between are batched into the next send. 0 or less: every change.
	/// </summary>
	public int ScreenUpdatesPerSecond { get; set; } = 8;

	/// <summary>
	/// How many characters all of one player's screens together may send per second. A screen
	/// over it sends later. 0 or less: no limit.
	/// </summary>
	public int DisplayCharsPerPlayerPerSecond { get; set; } = 32768;

	/// <summary>
	/// How far from a button a player may press it, in units (the host checks the presser's pawn).
	/// 0 or less: any distance.
	/// </summary>
	public float MaxPressDistance { get; set; } = 200;

	/// <summary>
	/// How many presses and releases one player may send to buttons per second. 0 or less: no limit.
	/// </summary>
	public int PressesPerSecond { get; set; } = 10;

	/// <summary>
	/// How many times per second a lamp or indicator sends its look (lit, colour, level) to clients,
	/// on average: up to this many quick changes go at once, then one per 1/rate seconds.
	/// Changes in between are batched into the next send, and each send counts a few characters
	/// against the owner's DisplayCharsPerPlayerPerSecond. 0 or less: every change.
	/// </summary>
	public int IndicatorUpdatesPerSecond { get; set; } = 10;

	/// <summary>
	/// Puts every cap back to its default.
	/// </summary>
	public void Reset()
	{
		var fresh = new CircuitComponentLimits();
		MaxAcceleration = fresh.MaxAcceleration;
		MaxRange = fresh.MaxRange;
		MinMass = fresh.MinMass;
		MaxMass = fresh.MaxMass;
		MaxHoverSpeed = fresh.MaxHoverSpeed;
		MaxCameraDistance = fresh.MaxCameraDistance;
		SoundsPerSecond = fresh.SoundsPerSecond;
		SoundsPerPlayerPerSecond = fresh.SoundsPerPlayerPerSecond;
		FinderScansPerSecond = fresh.FinderScansPerSecond;
		FinderMaxRange = fresh.FinderMaxRange;
		AllowHiddenPlayers = false;
		AllowHiddenProps = false;
		RangerTracesPerSecond = fresh.RangerTracesPerSecond;
		SocketScansPerSecond = fresh.SocketScansPerSecond;
		PhysicsQueriesPerTick = fresh.PhysicsQueriesPerTick;
		PhysicsQueriesPerOwnerPerTick = fresh.PhysicsQueriesPerOwnerPerTick;
		SoundsPerSecondTotal = fresh.SoundsPerSecondTotal;
		ScreenUpdatesPerSecond = fresh.ScreenUpdatesPerSecond;
		DisplayCharsPerPlayerPerSecond = fresh.DisplayCharsPerPlayerPerSecond;
		MaxPressDistance = fresh.MaxPressDistance;
		PressesPerSecond = fresh.PressesPerSecond;
		IndicatorUpdatesPerSecond = fresh.IndicatorUpdatesPerSecond;
	}
}
