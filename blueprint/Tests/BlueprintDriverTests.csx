/// <summary>
/// The paste driver cancels a paste whose player has left between steps, removing what it made,
/// without waiting for anyone's next Blueprint action. A paste whose player is still here runs on.
/// </summary>
public static class BlueprintDriverTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -3 );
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

			// A player who is still connected: the driver steps the paste to the end.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "the paste starts" );
			var job = BlueprintCallers.For( world.Caller ).Job;
			var driver = Game.ActiveScene.GetAllComponents<BlueprintPasteDriver>().FirstOrDefault( x => !x.GameObject.IsDestroyed );
			check.True( job is not null && driver is not null, "a driver runs the paste" );
			if ( job is null || driver is null ) return check.Result();

			check.Equal( world.Caller.Id, driver.OwnerId, "the driver knows whose paste it is" );
			check.True( !driver.Tick(), "one tick is not the whole paste" );
			check.Equal( 2, job.Spawned, "a tick brings in PastePerTick roots" );
			var ticks = 1;
			while ( !driver.Tick() && ticks < 20 ) ticks++;
			check.True( job.IsDone && !job.IsCancelled, "the connected player's paste finishes" );
			check.True( job.Roots.All( x => x.IsValid() && x.Enabled ), "every root is in" );

			// The player leaves mid-paste: the next tick cancels it, nobody else needs to act.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "a second paste starts" );
			var second = BlueprintCallers.For( world.Caller ).Job;
			var secondDriver = Game.ActiveScene.GetAllComponents<BlueprintPasteDriver>().FirstOrDefault( x => !x.GameObject.IsDestroyed );
			check.True( second is not null && secondDriver is not null, "it has a driver" );
			if ( second is null || secondDriver is null ) return check.Result();

			check.True( !secondDriver.Tick(), "it steps once while the player is here" );
			check.Equal( 2, second.Spawned, "two roots are in" );

			secondDriver.OwnerId = Guid.NewGuid();
			check.True( secondDriver.Tick(), "the tick after the player left ends the paste" );
			check.True( second.IsDone && second.IsCancelled, "the departed player's paste is cancelled" );
			check.True( second.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "everything it made is removed, spawned or not" );
			check.Equal( 2, second.Spawned, "no root came in after the player left" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
