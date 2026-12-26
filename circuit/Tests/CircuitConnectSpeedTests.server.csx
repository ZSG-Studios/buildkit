/// <summary>
/// 2000 parts joined by live wires (1000 objects each feeding a position into a gate): every gate
/// gets its place, follows it when everything moves, and a tick stays within the time budget.
/// </summary>
public static class CircuitConnectSpeedTests
{
	// One player's single part comes second, however many another player's deletion left waiting.
	static void CheckTurns( CircuitCheck check )
	{
		var many = Guid.NewGuid();
		var one = Guid.NewGuid();
		var orphans = new CircuitOrphans();
		for ( var i = 0; i < 5; i++ ) orphans.Add( CircuitConnectSpeed.Sink( i ), many );
		orphans.Add( CircuitConnectSpeed.Sink( 0 ), many );
		orphans.Add( CircuitConnectSpeed.Sink( 5 ), one );
		check.Equal( 6, orphans.Count, "a part waits once" );
		orphans.Take();
		check.True( orphans.Take() == CircuitConnectSpeed.Sink( 5 ), "the other owner's part is next" );
		while ( orphans.Take() is not null ) { }
		check.Equal( 0, orphans.Count, "and all are taken" );
	}

	public static string Run()
	{
		var check = new CircuitCheck();
		var policy = CircuitPolicy.Current();
		try
		{
			check.Equal( "", CircuitConnectSpeed.Build(), "1000 live wires were made" );
			var budget = policy.MaxWorkMsPerTick;

			CircuitConnectSpeed.Ticks( 40 );
			check.Equal( 1000, CircuitConnectSpeed.Arrived(), "every gate has its place" );

			// The first visits end while the build settles; from then on objects that stand still are not asked again.
			for ( var i = 0; i < 400 && CircuitFollow.State().Objects.Count < 1000; i++ ) CircuitSystem.Step( 0.05f );
			CircuitConnectSpeed.Ticks( 40 );
			var visits = CircuitFollow.State().Visits;
			var still = CircuitConnectSpeed.Ticks( 100 );
			check.Equal( visits, CircuitFollow.State().Visits, "nothing moving: no part is visited" );
			check.True( still.Average <= budget * 2 && still.Worst <= budget * 6,
				$"nothing changing: {still.Average:0.00} ms a tick, worst {still.Worst:0.00}" );

			CircuitConnectSpeed.Move( new Vector3( 0, 0, 100 ) );
			var moving = CircuitConnectSpeed.Ticks( 100 );
			check.Equal( 1000, CircuitConnectSpeed.Arrived(), "every gate follows its object within 5 seconds" );
			CircuitConnectSpeed.Ticks( 100 );
			var state = CircuitSystem.State();
			check.True( state.Queued.Count == 0 && state.Deferred.Count == 0, $"and evaluates soon after: {state.Queued.Count} still wait" );
			// The budget bounds the gates' own work; thinking and sweeping sit beside it.
			check.True( moving.Average <= budget * 3 && moving.Worst <= budget * 8,
				$"everything moving: {moving.Average:0.00} ms a tick, worst {moving.Worst:0.00}" );

			CircuitConnectSpeed.MoveByParent();
			CircuitConnectSpeed.Ticks( 100 );
			check.Equal( 1000, CircuitConnectSpeed.Arrived(), "an object its parent carries is followed" );
			check.True( CircuitConnectSpeed.MoveUnheard(), "the object was listened to" );
			CircuitConnectSpeed.Ticks( 100 );
			check.Equal( 1000, CircuitConnectSpeed.Arrived(), "a move the engine doesn't report is found too" );

			// 0.02 s ticks, as the game's own. The input still has its last value in the tick of the deletion.
			var on = CircuitConnectSpeed.DeleteSource();
			check.True( on >= 1 && on <= 2, $"a deleted source's input is off within 2 ticks, among 2000 parts: {on}" );
			var burst = CircuitConnectSpeed.DeleteFeeds( 300 );
			check.True( burst.Ticks <= 100, $"300 deleted sources: every input is clear after {burst.Ticks} ticks" );
			check.True( burst.Worst <= budget * 8, $"300 deleted sources: worst tick {burst.Worst:0.00} ms" );
			CheckTurns( check );

			// A tick shorter than the interval between passes: removed objects do not wait for the next one.
			CircuitConnectSpeed.Ticks( 40 );
			CircuitConnectSpeed.RemoveThings( 10 );
			CircuitSystem.Step( 0.02f );
			check.Equal( 0, CircuitConnectSpeed.LeftBehind( 10 ), "removed objects leave no place behind in the next tick, among 1000" );
			Log.Info( $"[connect speed] still {still.Average:0.000}/{still.Worst:0.000} ms, moving {moving.Average:0.000}/{moving.Worst:0.000} ms" );
		}
		finally
		{
			CircuitConnectSpeed.Clear();
		}

		return check.Result();
	}
}

/// <summary>What 300 deletions at once took.</summary>
public sealed class CircuitConnectBurst
{
	public int Ticks;
	public double Worst;
}

/// <summary>The fixture, kept apart so CircuitConnectAlloc.ps1 can count the memory its ticks take.</summary>
public static class CircuitConnectSpeed
{
	const int Pairs = 1000;
	static readonly List<CircuitTestRig> rigs = new();
	static readonly List<GameObject> things = new();
	static readonly List<CircuitComponent> sinks = new();
	static readonly List<CircuitComponent> feeds = new();

	/// <summary>"" or what was refused.</summary>
	public static string Build()
	{
		Clear();
		var policy = CircuitPolicy.Current();
		CircuitLimits.Reset();
		policy.LinksPerSecond = 0;
		policy.MaxWiresPerPlayer = 0;
		policy.MaxComponentsPerPlayer = 100000;
		var rig = new CircuitTestRig();
		rigs.Add( rig );

		var refused = "";
		for ( var i = 0; i < Pairs; i++ )
		{
			var at = new Vector3( 2000 + i % 40 * 20, i / 40 * 20, 500 );
			var thing = rig.Object( "speed_thing", at );
			var feed = CircuitConnectProbe.Make( rig );
			var sink = rig.Spawn( "gate.vector_length", at );
			feed.Ports.FindOutput( "OEntity" ).Value = CircuitValue.Of( thing );
			refused = rig.Wire( feed, "OEntity", sink, sink.Ports.Inputs[0].Id ) ?? "";
			if ( refused.Length > 0 ) break;
			things.Add( thing );
			sinks.Add( sink );
			feeds.Add( feed );
		}

		return refused;
	}

	/// <summary>Host ticks at 20 a second, each timed on the real clock.</summary>
	public static CircuitConnectTiming Ticks( int count )
	{
		var total = 0.0;
		var worst = 0.0;
		for ( var i = 0; i < count; i++ )
		{
			var start = CircuitClock.Now();
			CircuitSystem.Step( 0.05f );
			var took = CircuitClock.Now() - start;
			total += took;
			worst = Math.Max( worst, took );
		}

		return new CircuitConnectTiming { Average = total / Math.Max( 1, count ), Worst = worst };
	}

	/// <summary>The same ticks with nothing measured, for counting memory.</summary>
	public static void Quiet( int count )
	{
		for ( var i = 0; i < count; i++ ) CircuitSystem.Step( 0.05f );
	}

	public static void Move( Vector3 by )
	{
		foreach ( var thing in things ) thing.WorldPosition += by;
	}

	/// <summary>Puts the first object under another one and moves that one.</summary>
	public static void MoveByParent()
	{
		var parent = rigs[0].Object( "speed_parent", things[0].WorldPosition );
		things[0].SetParent( parent, true );
		parent.WorldPosition += new Vector3( 0, 0, 50 );
	}

	/// <summary>Moves the last object with its hook taken off, as after a script reload.</summary>
	public static bool MoveUnheard()
	{
		var thing = things[things.Count - 1];
		if ( !CircuitFollow.State().Objects.TryGetValue( thing, out var item ) || !item.Armed ) return false;
		thing.Transform.OnTransformChanged -= item.Hook;
		thing.WorldPosition += new Vector3( 0, 0, 50 );
		return true;
	}

	/// <summary>Removes the last <paramref name="count"/> objects at once.</summary>
	public static void RemoveThings( int count )
	{
		for ( var i = things.Count - count; i < things.Count; i++ ) things[i].DestroyImmediate();
	}

	/// <summary>How many gates of those objects still hold a place.</summary>
	public static int LeftBehind( int count )
	{
		var left = 0;
		for ( var i = sinks.Count - count; i < sinks.Count; i++ )
			if ( sinks[i].Input( sinks[i].Ports.Inputs[0].Id ).Vector != Vector3.Zero ) left++;
		return left;
	}

	/// <summary>Deletes a source that is on. Returns the ticks until the input it fed is off, 0 when it never was
	/// on, 1000 when it stays on.</summary>
	public static int DeleteSource()
	{
		var source = CircuitConnectProbe.Make( rigs[0] );
		var target = CircuitConnectProbe.Make( rigs[0] );
		if ( rigs[0].Wire( source, "OBool", target, "IBool" ) is not null ) return 0;
		CircuitSystem.Step( 0.02f );
		source.Say( "OBool", CircuitValue.Of( true ) );
		CircuitSystem.Step( 0.02f );
		if ( !target.Input( "IBool" ).IsOn ) return 0;
		source.GameObject.DestroyImmediate();
		for ( var tick = 1; tick <= 200; tick++ )
		{
			CircuitSystem.Step( 0.02f );
			if ( !target.Input( "IBool" ).IsOn ) return tick;
		}
		return 1000;
	}

	/// <summary>Deletes the first <paramref name="count"/> sources at once and ticks until their inputs are clear.</summary>
	public static CircuitConnectBurst DeleteFeeds( int count )
	{
		for ( var i = 0; i < count; i++ ) feeds[i].GameObject.DestroyImmediate();
		var result = new CircuitConnectBurst();
		while ( result.Ticks < 200 )
		{
			var start = CircuitClock.Now();
			CircuitSystem.Step( 0.02f );
			result.Worst = Math.Max( result.Worst, CircuitClock.Now() - start );
			result.Ticks++;
			var left = 0;
			for ( var i = 0; i < count; i++ ) if ( sinks[i].Wires.Count > 0 ) left++;
			if ( left == 0 ) break;
		}
		return result;
	}

	public static CircuitComponent Sink( int i ) => sinks[i];

	/// <summary>How many gates hold their object's place as it is now.</summary>
	public static int Arrived()
	{
		var arrived = 0;
		for ( var i = 0; i < sinks.Count; i++ )
			if ( sinks[i].Input( sinks[i].Ports.Inputs[0].Id ).Vector.Distance( things[i].WorldPosition ) < 1 ) arrived++;
		return arrived;
	}

	public static void Clear()
	{
		foreach ( var made in rigs ) made.Dispose();
		rigs.Clear();
		things.Clear();
		sinks.Clear();
		feeds.Clear();
		CircuitPolicy.Current().Reset();
		CircuitLimits.Reset();
	}
}

public sealed class CircuitConnectTiming
{
	public double Average;
	public double Worst;
}
