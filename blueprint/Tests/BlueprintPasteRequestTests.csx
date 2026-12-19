/// <summary>
/// The paste request never reads: a 200-prop paste is checked (shape, reach, spawn events, allowances)
/// and put in line, returning Count 0 of Total with nothing read, within 5 ms once the scripts are warm.
/// The runner reads it on the next step.
/// </summary>
public static class BlueprintPasteRequestTests
{
	const double RequestBudgetMs = 5;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 12 );
		var scene = Game.ActiveScene;
		try
		{
			for ( var x = 0; x < 20; x++ )
			{
				for ( var y = 0; y < 10; y++ ) world.Prop( new Vector3( x * 40f, y * 40f, 0f ), "request_prop" );
			}

			check.Equal( null, world.CopyArea( new Vector3( 19 * 20f, 9 * 20f, 0f ), 20 * 40f + 100f, false ), "the area copy works" );
			check.Equal( 200, world.LastCount, "with every prop" );

			// Warm: the first request of a fresh script load compiles its paths.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "a first paste is taken" );
			BlueprintPasteDriver.StopAll( scene );
			BlueprintCallers.For( world.Caller ).Job = null;

			var times = new List<double>();
			for ( var i = 0; i < 3; i++ )
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				var result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
				{
					Caller = world.Caller,
					Player = world.Player,
					Point = world.Base + new Vector3( 0f, 0f, 600f )
				} );
				times.Add( watch.Elapsed.TotalMilliseconds );

				var job = BlueprintCallers.For( world.Caller ).Job;
				check.True( !result.Refused, "the request is taken: " + result.Reason );
				check.Equal( 0, result.Count, "it reports nothing in yet" );
				check.Equal( 200, result.Total, "and every root to come" );
				check.True( job is { ReadObjects: 0, IsReading: false, IsPrepared: false }, "nothing is read in the request" );
				check.True( job is not null && job.Roots.Count == 0, "no object exists yet" );
				check.Equal( 1, BlueprintPasteDriver.Queued( scene ), "it waits in line for the runner" );

				BlueprintPasteDriver.StopAll( scene );
				BlueprintCallers.For( world.Caller ).Job = null;
			}

			var best = times.Min();
			check.True( best <= RequestBudgetMs, $"a warm request returns within {RequestBudgetMs} ms: {string.Join( ", ", times.Select( x => x.ToString( "0.##" ) ) )}" );

			// The next step reads it.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "another paste is taken" );
			var queued = BlueprintCallers.For( world.Caller ).Job;
			var driver = BlueprintPasteDriver.Find( scene );
			driver.NewTick();
			driver.StepPastes();
			check.True( queued is not null && queued.ReadProgress > 0, "the runner reads it on its next step" );
			world.Track( queued?.Roots ?? new List<GameObject>() );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
