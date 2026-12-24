//
// Generated from shared/server/FixedPressure.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
//

/// <summary>Optional bulk work shares the scene clock. Player controls never wait on this sample.</summary>
public sealed class CircuitFixedPressure
{
	System.IDisposable startHook, endHook;
	Scene hooked;
	// Real time, not the addon clock, which tests move by hand.
	readonly System.Diagnostics.Stopwatch sinceStart = new();
	double start, previous, gap, completed;
	bool open, observed, unmeasured;

	public void Attach( Scene scene )
	{
		if ( startHook is not null || !Networking.IsHost ) return;
		hooked = scene;
		sinceStart.Restart();
		startHook = scene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, -10000, Start, "Circuit", "Start fixed sample" );
		endHook = scene.AddHook( GameObjectSystem.Stage.FinishFixedUpdate, 10000, Finish, "Circuit", "Finish fixed sample" );
	}

	public void Detach()
	{
		startHook?.Dispose();
		endHook?.Dispose();
		startHook = endHook = null;
		hooked = null;
		open = observed = unmeasured = false;
		start = previous = gap = completed = 0;
	}

	void Start()
	{
		sinceStart.Restart();
		unmeasured = false;
		var now = CircuitClock.Now();
		var fresh = !open && observed && now >= start + completed;
		previous = fresh ? completed : 0;
		gap = fresh ? now - start : 0;
		start = now;
		observed = false;
		open = true;
	}

	void Finish()
	{
		completed = Math.Max( 0, CircuitClock.Now() - start );
		observed &= open;
		open = false;
	}

	public static bool Pressured( double interval, double elapsed, double prior, double separation )
	{
		if ( !double.IsFinite( interval ) || interval <= 0 ) return true;
		return elapsed < 0 || elapsed >= interval * 0.8 || prior >= interval * 0.8 || separation >= interval * 1.5;
	}

	// A script reload leaves the engine holding hooks that no longer call anything. The caller's own fixed
	// update survives it, so a sample with no start for a second takes new hooks. Until one of them calls, the step
	// is not measured and work goes on in its normal small amounts: a dead sample must never hold it for good.
	void Rehook()
	{
		if ( hooked is null || !hooked.IsValid() || sinceStart.ElapsedMilliseconds < 1000 ) return;
		var scene = hooked;
		Detach();
		Attach( scene );
		unmeasured = true;
	}

	public bool Busy()
	{
		Rehook();
		if ( unmeasured ) return false;
		if ( !open ) return true;
		observed = true;
		return Pressured( CircuitTickMeter.State().IntervalMs, CircuitClock.Now() - start, previous, gap );
	}
}