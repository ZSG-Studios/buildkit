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
