//
// Generated from shared/server/TickMeter.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>
/// What <see cref="BlueprintTickMeter"/> has measured: the last 512 ticks of Blueprint's host
/// work, lifetime totals, and catch-up detection.
/// </summary>
public sealed class BlueprintTickMeterState
{
	/// <summary>
	/// The last 512 tick times in milliseconds, written round at <see cref="Head"/>.
	/// </summary>
	public readonly double[] Ring = new double[512];

	/// <summary>
	/// Reused by <see cref="BlueprintTickMeter.P"/> to sort a copy of <see cref="Ring"/>.
	/// </summary>
	public readonly double[] Sorted = new double[512];

	/// <summary>
	/// Where the next tick time goes in <see cref="Ring"/>.
	/// </summary>
	public int Head { get; set; }

	/// <summary>
	/// Ticks measured (lifetime).
	/// </summary>
	public long Ticks { get; set; }

	/// <summary>
	/// Milliseconds over every measured tick (lifetime).
	/// </summary>
	public double TotalMs { get; set; }

	/// <summary>
	/// The last tick's milliseconds.
	/// </summary>
	public double LastMs { get; set; }

	/// <summary>
	/// The slowest tick's milliseconds (lifetime).
	/// </summary>
	public double MaxMs { get; set; }

	/// <summary>
	/// Ticks that took more than 8 ms, the documented Buildkit total.
	/// </summary>
	public int Over8 { get; set; }

	/// <summary>
	/// Ticks that took longer than the fixed interval itself (20 ms at 50 Hz).
	/// </summary>
	public int Over20 { get; set; }

	/// <summary>
	/// When the previous step started.
	/// </summary>
	public double LastStepAt { get; set; }

	/// <summary>
	/// The fixed interval the last step reported, in milliseconds.
	/// </summary>
	public double IntervalMs { get; set; }

	/// <summary>
	/// Whether <see cref="BlueprintTickMeter.BeginTick"/> reports catch-up steps. Tests that drive
	/// ticks directly turn it off.
	/// </summary>
	public bool DetectCatchUp { get; set; } = true;

	/// <summary>
	/// Catch-up steps seen (lifetime).
	/// </summary>
	public long CatchUps { get; set; }

	/// <summary>
	/// When the current tick started.
	/// </summary>
	public double TickStart { get; set; }

	/// <summary>
	/// True between <see cref="BlueprintTickMeter.BeginTick"/> and <see cref="BlueprintTickMeter.EndTick"/>,
	/// so work that starts on its own (an undo burst) can tell whether a fixed step's window is open.
	/// </summary>
	public bool InTick { get; set; }
}

/// <summary>
/// Measures Blueprint's host work per fixed step and spots catch-up steps (the engine running two or
/// more steps in one frame). The addon's fixed update calls <see cref="BeginTick"/> first and
/// <see cref="EndTick"/> last; that is two clock reads per tick.
/// </summary>
public static class BlueprintTickMeter
{
	static readonly BlueprintTickMeterState state = new();

	/// <summary>
	/// The meter's numbers.
	/// </summary>
	public static BlueprintTickMeterState State() => state;

	/// <summary>
	/// Starts a tick. <paramref name="intervalMs"/> is the fixed interval (Time.Delta × 1000 in
	/// OnFixedUpdate). Returns true on a catch-up step: one that starts less than half an interval
	/// after the previous one. Bulk and Removal lanes skip those.
	/// </summary>
	public static bool BeginTick( double intervalMs )
	{
		var now = BlueprintClock.Now();
		var catchUp = state.DetectCatchUp && state.LastStepAt > 0 && now - state.LastStepAt < 0.5 * intervalMs;
		if ( catchUp ) state.CatchUps++;
		state.LastStepAt = now;
		state.IntervalMs = intervalMs;
		state.TickStart = now;
		state.InTick = true;
		return catchUp;
	}

	/// <summary>
	/// Ends the tick <see cref="BeginTick"/> started and records how long it took.
	/// </summary>
	public static void EndTick()
	{
		state.InTick = false;
		var ms = Math.Max( 0.0, BlueprintClock.Now() - state.TickStart );
		state.Ring[state.Head] = ms;
		state.Head = ( state.Head + 1 ) % state.Ring.Length;
		state.Ticks++;
		state.TotalMs += ms;
		state.LastMs = ms;
		if ( ms > state.MaxMs ) state.MaxMs = ms;
		if ( ms > 8 ) state.Over8++;
		if ( ms > ( state.IntervalMs > 0 ? state.IntervalMs : 20 ) ) state.Over20++;
	}

	/// <summary>
	/// The <paramref name="percent"/>th percentile of the recorded tick times (P(99), P(100) for the
	/// max of the window). Sorts a copy, so tests and admin commands only.
	/// </summary>
	public static double P( int percent )
	{
		var count = (int)Math.Min( state.Ticks, (long)state.Ring.Length );
		if ( count == 0 ) return 0;
		Array.Copy( state.Ring, state.Sorted, state.Ring.Length );
		// Before the ring is full only the first 'count' slots hold ticks.
		Array.Sort( state.Sorted, 0, count );
		var index = (int)Math.Ceiling( Math.Clamp( percent, 0, 100 ) / 100.0 * count ) - 1;
		return state.Sorted[Math.Clamp( index, 0, count - 1 )];
	}

	/// <summary>
	/// Forgets every measurement. Tests and admin commands only.
	/// </summary>
	public static void Clear()
	{
		Array.Clear( state.Ring );
		Array.Clear( state.Sorted );
		state.Head = 0;
		state.Ticks = 0;
		state.TotalMs = 0;
		state.LastMs = 0;
		state.MaxMs = 0;
		state.Over8 = 0;
		state.Over20 = 0;
		state.LastStepAt = 0;
		state.IntervalMs = 0;
		state.DetectCatchUp = true;
		state.CatchUps = 0;
		state.TickStart = 0;
		state.InTick = false;
	}
}
