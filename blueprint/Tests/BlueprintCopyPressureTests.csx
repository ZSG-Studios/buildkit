/// <summary>Independent copy slots share one local transport in this solo fixture.</summary>
public static class BlueprintCopyPressureTests
{
	public static string Run()
	{
		if ( BlueprintRemoval.Queue().PendingCount != 0 ) return "requires idle Blueprint removal";
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 18 );
		var prior = BlueprintClock.State().Override;
		try
		{
			var policy = BlueprintPolicy.Current();
			policy.CopySliceRoots = 1;
			policy.CopyMsPerTick = 0.1;
			policy.RemovalMsPerTick = 0.5;
			var driver = BlueprintPasteDriver.For( Game.ActiveScene );
			var roots = new List<GameObject> { world.Prop( Vector3.Zero ), world.Prop( Vector3.Up * 40 ) };
			var first = QueueCopy( driver, roots );
			var second = QueueCopy( driver, roots );
			var removed = world.Prop( Vector3.Up * 80 );
			BlueprintRemoval.Take( new[] { removed }, world.Caller.Id, null, 64 );
			var now = 1000.0;
			BlueprintClock.State().Override = () =>
			{
				now += 0.2;
				return now;
			};

			driver.Tick( false, 20, 20, 16, now );
			driver.Tick( false, 20, 30, 0, now );
			driver.Tick( false, 20, 20, 0, now - 16 );
			driver.Tick( true, 20, 20, 0, now );
			check.True( first.Done == 0 && second.Done == 0 && BlueprintRemoval.IsPending( removed ),
				"prior overload, long gap, late start and catch-up defer copy and removal" );
			driver.Tick( false, 20, 20, 0, now );
			check.True( first.Done == 1 && second.Done == 0 && BlueprintRemoval.Queue().PendingCount == 0,
				"first healthy step serves the oldest copy and removes the pending root" );
			var third = QueueCopy( driver, roots );
			driver.Tick( false, 20, 20, 0, now );
			check.True( first.Done == 1 && second.Done == 1 && third.Done == 0, "new copy cannot jump the waiting slot" );
			driver.Tick( false, 20, 20, 0, now );
			check.True( first.Done == 2 && second.Done == 1 && third.Done == 0, "rotation survives a later arrival" );
			driver.Tick( false, 20, 20, 0, now );
			check.True( third.Done == 1, "new copy gets its turn after both earlier slots" );
		}
		finally
		{
			BlueprintClock.State().Override = prior;
			BlueprintRemoval.Flush();
			world.Clean();
		}
		return check.Result();
	}

	static BlueprintCopyJob QueueCopy( BlueprintPasteDriver driver, List<GameObject> roots )
	{
		var session = new BlueprintCaller();
		var job = new BlueprintCopyJob( Game.ActiveScene, session, Connection.Local, roots,
			new Transform( roots[0].WorldPosition ), null );
		session.CopyJob = job;
		driver.EnqueueCopy( job );
		return job;
	}
}
