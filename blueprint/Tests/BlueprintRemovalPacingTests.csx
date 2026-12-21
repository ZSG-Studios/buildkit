/// <summary>Removal uses available capacity immediately, including after the target time.</summary>
public static class BlueprintRemovalPacingTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 11 );
		var clock = BlueprintClock.State();
		var now = new double[] { 1000 };
		try
		{
			var policy = BlueprintPolicy.Current();
			policy.Reset();
			check.Equal( 120.0, BlueprintPolicy.MaxRemovalSeconds, "removal target in seconds" );
			check.Equal( 0.5, policy.RemovalMsPerTick, "independent removal time lane" );
			check.Equal( 64, policy.RemoveObjectsPerTick, "default removal object cap" );
			clock.Override = () => now[0];
			var driver = BlueprintPasteDriver.For( Game.ActiveScene );
			var owner = Guid.NewGuid();
			policy.RemoveObjectsPerTick = 2;

			// All arrivals have the same timestamp. Submission order breaks ties.
			var a = Batch( world, "a", 3 );
			var b = Batch( world, "b", 3 );
			var c = Batch( world, "c", 1 );
			var d = Batch( world, "d", 1 );
			driver.StepRemoval( false );
			Submit( owner, a );
			check.True( Gone( a[2] ) && Gone( a[1] ) && Pending( a[0] ), "the first burst fills its window, newest root first" );
			Submit( owner, b );
			Submit( owner, c );
			check.True( Pending( a[0] ) && b.All( x => Pending( x ) ) && Pending( c[0] ), "no extra capacity for later bursts or a small undo" );
			check.Equal( 2, driver.StepRemoval( false ), "one step crosses the batch boundary" );
			check.True( Gone( a[0] ) && Gone( b[2] ) && Pending( b[1] ) && Pending( b[0] ) && Pending( c[0] ), "finish A before starting B" );
			Submit( owner, d );
			check.Equal( 2, driver.StepRemoval( false ), "new arrivals cannot starve B" );
			check.True( Gone( b[1] ) && Gone( b[0] ) && Pending( c[0] ) && Pending( d[0] ), "both small undos still wait" );
			check.Equal( 2, driver.StepRemoval( false ), "both small undos fit" );
			check.True( Gone( c[0] ) && Gone( d[0] ), "small undos retire" );

			// With a single turn per step, the second owner must run before the first drains.
			policy.RemoveObjectsPerTick = 1;
			driver.StepRemoval( true );
			var first = Batch( world, "first", 2 );
			var second = Batch( world, "second", 2 );
			Submit( owner, first );
			Submit( Guid.NewGuid(), second );
			check.True( first.All( x => Pending( x ) ) && second.All( x => Pending( x ) ), "catch-up admits inert roots only" );
			now[0] += BlueprintPolicy.MaxRemovalSeconds * 1000;
			check.Equal( 0, driver.StepRemoval( true ), "deadline cannot override catch-up" );
			check.True( first.All( x => Pending( x ) ) && second.All( x => Pending( x ) ), "no loss at deadline" );
			now[0] += 1;
			check.Equal( 1, driver.StepRemoval( false ), "overdue work still respects the cap" );
			check.True( Gone( first[1] ) && Pending( first[0] ) && second.All( x => Pending( x ) ), "first owner gets one turn" );
			check.Equal( 1, driver.StepRemoval( false ), "second turn" );
			check.True( Gone( second[1] ) && Pending( second[0] ) && Pending( first[0] ), "second owner gets the next turn" );
			check.Equal( 1, driver.StepRemoval( false ), "first owner finishes" );
			check.True( Gone( first[0] ) && Pending( second[0] ), "ring resumes after the last turn" );
			check.Equal( 1, driver.StepRemoval( false ), "second owner finishes" );
			check.True( Gone( second[0] ), "no overdue remainder" );

			// Each mark/charge pair costs exactly 0.25 ms. No waiting for real time.
			policy.RemoveObjectsPerTick = 64;
			driver.StepRemoval( true );
			var timed = Batch( world, "timed", 5 );
			Submit( owner, timed );
			now[0] += BlueprintPolicy.MaxRemovalSeconds * 1000 + 1;
			clock.Override = () => now[0] += 0.25;
			check.Equal( 2, driver.StepRemoval( false ), "overdue removal fills but cannot exceed the time lane" );
			check.True( Gone( timed[4] ) && Gone( timed[3] ) && Pending( timed[2] ) && Pending( timed[1] ) && Pending( timed[0] ),
				"remaining roots are still inert and queued" );
			clock.Override = () => now[0];
			check.Equal( 3, driver.StepRemoval( false ), "healthy capacity immediately drains the remainder" );
			check.True( timed.All( x => Gone( x ) ), "all timed roots destroyed" );
			check.Equal( 0, BlueprintRemoval.Queue().PendingCount, "nothing pending before cleanup" );
			check.Equal( 0, BlueprintRemoval.Queue().OwnerCount, "no owners retained" );
		}
		finally
		{
			clock.Override = null;
			world.Clean();
		}
		return check.Result();
	}

	static List<GameObject> Batch( BlueprintTestWorld world, string name, int count )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < count; i++ ) roots.Add( new GameObject( true, "blueprint_pacing_" + name + i ) );
		world.Track( roots );
		return roots;
	}

	static void Submit( Guid owner, List<GameObject> roots ) =>
		BlueprintPasteDriver.RemoveRoots( Game.ActiveScene, roots, owner, false );

	static bool Pending( GameObject root ) => root.IsValid() && !root.IsDestroyed && !root.Enabled && !root.Active &&
		(root.Flags & GameObjectFlags.NotSaved) != 0 && BlueprintRemoval.IsPending( root );

	static bool Gone( GameObject root ) => !root.IsValid() || root.IsDestroyed;
}
