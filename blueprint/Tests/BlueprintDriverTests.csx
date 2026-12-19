/// <summary>
/// The scene's one paste runner steps a paste PastePerTick roots per tick to the end, and cancels a
/// paste whose player has left between steps, removing what it made, without waiting for anyone's
/// next Blueprint action. Its tick also drops departed players' state, at most once a second.
/// </summary>
public static class BlueprintDriverTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -3 );
		var scene = Game.ActiveScene;
		try
		{
			var first = world.Prop( Vector3.Zero );
			var previous = first;
			for ( var i = 1; i < 6; i++ )
			{
				var next = world.Prop( new Vector3( 60f * i, 0f, 0f ) );
				world.Weld( previous, next );
				previous = next;
			}

			check.Equal( null, world.Copy( first ), "the chain copies" );
			BlueprintPolicy.Current().PastePerTick = 2;

			// A player who is still connected: the runner steps the paste to the end.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "the paste starts" );
			var job = BlueprintCallers.For( world.Caller ).Job;
			var driver = BlueprintPasteDriver.Find( scene );
			check.True( job is not null && driver is not null, "the scene's runner has the paste" );
			if ( job is null || driver is null ) return check.Result();

			check.Equal( 1, scene.GetAllComponents<BlueprintPasteDriver>().Count( x => !x.GameObject.IsDestroyed ), "one runner for the scene" );
			check.Equal( world.Caller.Id, job.OwnerId, "the paste knows whose it is" );
			check.Equal( 1, driver.QueuedCount, "the request only puts it in line" );
			check.Equal( 0, job.ReadObjects, "nothing is read in the request" );
			check.True( driver.StepPastes() > 0, "a tick brings objects in" );
			check.Equal( 2, job.Spawned, "a tick brings in PastePerTick roots" );
			check.Equal( 1, driver.RunningCount, "it is running" );
			var ticks = 1;
			while ( !job.IsDone && ticks < 20 )
			{
				driver.StepPastes();
				ticks++;
			}

			check.True( job.IsDone && !job.IsCancelled, "the connected player's paste finishes" );
			check.True( job.Roots.All( x => x.IsValid() && x.Enabled ), "every root is in" );
			check.Equal( 0, driver.RunningCount, "a finished paste leaves the runner" );

			// The player leaves mid-paste: the next tick cancels it, nobody else needs to act.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "a second paste starts" );
			var second = BlueprintCallers.For( world.Caller ).Job;
			check.True( second is not null && second != job, "it is a new paste" );
			if ( second is null || second == job ) return check.Result();

			driver.StepPastes();
			check.Equal( 2, second.Spawned, "two roots are in" );

			second.OwnerId = Guid.NewGuid();
			check.Equal( 0, driver.RunningCount, "a departed player's paste no longer counts as running" );
			driver.StepPastes();
			check.True( second.IsDone && second.IsCancelled, "the departed player's paste is cancelled" );
			check.True( second.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "everything it made is removed, spawned or not" );
			check.Equal( 2, second.Spawned, "no root came in after the player left" );

			// The tick drops a departed player's state without any Blueprint action.
			var gone = Guid.NewGuid();
			BlueprintCallers.Adopt( gone, new BlueprintCaller() );
			var before = BlueprintCallers.Count();
			driver.Tick();
			check.Equal( before - 1, BlueprintCallers.Count(), "the runner's tick prunes departed players" );
			BlueprintCallers.Adopt( gone, new BlueprintCaller() );
			driver.Tick();
			check.Equal( before, BlueprintCallers.Count(), "but at most once a second" );
			BlueprintCallers.Release( gone );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
