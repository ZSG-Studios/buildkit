//
// Generated from shared/server/Clock.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in circuit/Assets/circuit/Server and is never sent to clients.
//

/// <summary>
/// The test seam of <see cref="CircuitClock"/>. Production leaves <see cref="Override"/> null.
/// </summary>
public sealed class CircuitClockState
{
	/// <summary>
	/// When set, <see cref="CircuitClock.Now"/> returns this instead of the real time. Tests only,
	/// and a test that sets it clears it again in a finally block.
	/// </summary>
	public System.Func<double> Override { get; set; }
}

/// <summary>
/// Circuit's one host clock, in milliseconds since the scripts loaded. Every budget and meter
/// reads time only through <see cref="Now"/>, so tests can drive time exactly. The stopwatch is
/// never reset (Stopwatch.Reset isn't available to scripts), so reading it allocates nothing.
/// </summary>
public static class CircuitClock
{
	static readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
	static readonly CircuitClockState state = new();

	/// <summary>
	/// The clock's test seam.
	/// </summary>
	public static CircuitClockState State() => state;

	/// <summary>
	/// Milliseconds since the scripts loaded, or the test override when one is set.
	/// </summary>
	public static double Now() => state.Override is null ? watch.Elapsed.TotalMilliseconds : state.Override();
}
