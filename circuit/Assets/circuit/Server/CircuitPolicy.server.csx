//
// Host only. Circuit's limits. Permissive in Sandbox; DarkRP Next (or a server addon) changes the
// values on CircuitPolicy.Current() at startup.
//

/// <summary>
/// Circuit's limits on the host.
/// </summary>
public sealed class CircuitPolicySettings
{
	/// <summary>
	/// How many times one component may evaluate in one tick. A feedback loop (a NOT gate wired
	/// into itself, say) runs this many steps per tick and carries on next tick instead of hanging.
	/// </summary>
	public int MaxEvaluationsPerTick { get; set; } = 4;

	/// <summary>
	/// How many evaluations all components together may run in one tick. The rest wait a tick.
	/// </summary>
	public int MaxWorkPerTick { get; set; } = 20000;

	/// <summary>
	/// How many wires may feed one component.
	/// </summary>
	public int MaxWiresPerComponent { get; set; } = 64;

	/// <summary>
	/// How often (in ticks) changed readouts are sent to clients for the inspect tool.
	/// </summary>
	public int ReadoutEveryTicks { get; set; } = 5;

	/// <summary>
	/// How many Circuit components one player may own at once. 0 or less: no limit.
	/// </summary>
	public int MaxComponentsPerPlayer { get; set; } = 1000;

	/// <summary>
	/// How many components one player may place per second. 0 or less: no limit.
	/// </summary>
	public int SpawnsPerSecond { get; set; } = 10;

	/// <summary>
	/// How many wires one player may make per second. 0 or less: no limit.
	/// </summary>
	public int LinksPerSecond { get; set; } = 30;

	/// <summary>
	/// The caps on what components do to the world (force, range, mass, sound…).
	/// </summary>
	public CircuitComponentLimits Components { get; set; } = new();

	/// <summary>
	/// Puts every limit back to its default, the component caps included.
	/// </summary>
	public void Reset()
	{
		var fresh = new CircuitPolicySettings();
		MaxEvaluationsPerTick = fresh.MaxEvaluationsPerTick;
		MaxWorkPerTick = fresh.MaxWorkPerTick;
		MaxWiresPerComponent = fresh.MaxWiresPerComponent;
		ReadoutEveryTicks = fresh.ReadoutEveryTicks;
		MaxComponentsPerPlayer = fresh.MaxComponentsPerPlayer;
		SpawnsPerSecond = fresh.SpawnsPerSecond;
		LinksPerSecond = fresh.LinksPerSecond;
		Components ??= new CircuitComponentLimits();
		Components.Reset();
	}
}

/// <summary>
/// Where host code reads Circuit's limits.
/// </summary>
public static class CircuitPolicy
{
	static readonly CircuitPolicySettings current = new();

	/// <summary>
	/// The limits in force. Change the values, not the object.
	/// </summary>
	public static CircuitPolicySettings Current() => current;
}
