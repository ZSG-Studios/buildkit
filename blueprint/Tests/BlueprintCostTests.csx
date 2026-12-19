/// <summary>
/// What Blueprint's hot paths cost the host, timed with a fresh Stopwatch each: an area copy of 200
/// props, the shape check that refuses a bad paste before any reading, the paste request (which reads
/// nothing), each runner tick of that paste under the default read and time budgets, a
/// scene-reference lookup by id against a walk over the whole scene, and building the joint links.
/// Budgets are generous, several times what was measured (README, Performance and limits), so the
/// test catches a path going back to scanning everything, not ordinary noise.
/// </summary>
public static class BlueprintCostTests
{
	/// <summary>
	/// Set to true while measuring: the test then returns its numbers as a failure, so tools/Test.ps1
	/// prints them. Leave it false when committing.
	/// </summary>
	public static readonly bool Show = false;

	const int Columns = 20;
	const int Rows = 10;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -11 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		var numbers = new List<string>();
		try
		{
			for ( var x = 0; x < Columns; x++ )
			{
				for ( var y = 0; y < Rows; y++ ) world.Prop( new Vector3( x * 40f, y * 40f, 0f ), "blueprint_cost_prop" );
			}

			var count = Columns * Rows;
			var watch = System.Diagnostics.Stopwatch.StartNew();
			var copy = world.CopyArea( new Vector3( (Columns - 1) * 20f, (Rows - 1) * 20f, 0f ), Columns * 40f + 100f, false );
			var copyMs = watch.Elapsed.TotalMilliseconds;
			check.Equal( null, copy, "the area copy works" );
			check.Equal( count, world.LastCount, "with every prop" );
			numbers.Add( $"copy_{count}_ms={copyMs:0.##}" );

			var clip = BlueprintCallers.For( world.Caller ).Clip;
			if ( clip is null ) return check.Result();

			watch = System.Diagnostics.Stopwatch.StartNew();
			var shape = BlueprintShape.Read( clip.Data.Objects );
			var shapeReadMs = watch.Elapsed.TotalMilliseconds;
			watch = System.Diagnostics.Stopwatch.StartNew();
			var refused = shape.Check( new Transform( world.Base ), world.Player.WorldPosition, 10f, policy.MaxScale );
			var shapeCheckMs = watch.Elapsed.TotalMilliseconds;
			check.Equal( "blueprint.refuse.too_far", refused, "the shape check refuses a paste out of reach" );
			numbers.Add( $"shape_read_ms={shapeReadMs:0.###}" );
			numbers.Add( $"shape_check_ms={shapeCheckMs:0.###}" );

			var driver = BlueprintPasteDriver.For( scene );
			driver.NewTick();

			// The runner's default read count and Paste lane, as a server runs them.
			policy.PrepareObjectsPerTick = 8;
			policy.PasteMsPerTick = 1.5;
			watch = System.Diagnostics.Stopwatch.StartNew();
			var paste = world.Paste( new Vector3( 0f, 0f, 600f ) );
			var pasteMs = watch.Elapsed.TotalMilliseconds;
			check.Equal( null, paste, "the paste starts" );
			var job = BlueprintCallers.For( world.Caller ).Job;
			check.True( job is { IsPrepared: false, ReadObjects: 0 }, "the request reads nothing" );
			numbers.Add( $"paste_request_{count}_ms={pasteMs:0.##}" );
			if ( job is null ) return check.Result();

			// The read alone, without the request's checks: what one paste of this size costs its tick.
			var alone = new BlueprintPasteJob( scene, world.Caller, clip.Data, new Transform( world.Base + new Vector3( 0f, 0f, 900f ) ), true, true );
			watch = System.Diagnostics.Stopwatch.StartNew();
			var aloneRefused = alone.Prepare();
			var readMs = watch.Elapsed.TotalMilliseconds;
			world.Track( alone.Roots );
			check.Equal( null, aloneRefused, "the paste reads on its own" );
			numbers.Add( $"read_{count}_ms={readMs:0.##}" );
			alone.Cancel();

			var ticks = new List<double>();
			var objects = new List<int>();
			var items = new List<double>();
			var guard = 0;
			while ( !job.IsDone && guard++ < 500 )
			{
				watch = System.Diagnostics.Stopwatch.StartNew();
				driver.NewTick();
				objects.Add( driver.StepPastes() );
				ticks.Add( watch.Elapsed.TotalMilliseconds );
				items.Add( driver.Paste.LargestItemMs );
			}

			check.True( job.IsDone && !job.IsCancelled, "the paste finishes" );
			check.True( objects.Max() <= Math.Min( policy.PasteObjectsPerTick, policy.PastePerTick ), "no tick brings in more than one paste's budget" );
			// The first step compiles the runner's paths in a fresh script load (cold); the rest are warm.
			var warm = ticks.Skip( 1 ).DefaultIfEmpty( 0 ).Max();
			numbers.Add( $"ticks={ticks.Count} tick_avg_ms={ticks.Average():0.###} tick_first_ms={ticks[0]:0.###} tick_max_warm_ms={warm:0.###} largest_item_ms={items.Max():0.###}" );

			// The scene snapshot a tick's pastes share when they refer outside themselves: one walk, then lookups.
			var ids = scene.GetAllObjects( false ).Take( 200 ).Select( x => x.Id.ToString() ).ToList();
			var snapshot = new BlueprintSceneIds( scene );
			watch = System.Diagnostics.Stopwatch.StartNew();
			snapshot.Contains( ids[0] );
			var walkMs = watch.Elapsed.TotalMilliseconds;
			watch = System.Diagnostics.Stopwatch.StartNew();
			var found = ids.Count( x => snapshot.Contains( x ) );
			var lookupMs = watch.Elapsed.TotalMilliseconds;
			check.Equal( ids.Count, found, "every live id is found" );
			check.Equal( 1, snapshot.Walks, "with one walk" );
			numbers.Add( $"scene_walk_ms={walkMs:0.###} lookup_200_ids_ms={lookupMs:0.###} scene_objects={scene.GetAllObjects( false ).Count()}" );

			watch = System.Diagnostics.Stopwatch.StartNew();
			BlueprintSelector.JointLinks( scene );
			numbers.Add( $"joint_links_ms={watch.Elapsed.TotalMilliseconds:0.###}" );

			check.True( copyMs < 5000, $"copying {count} props took {copyMs:0} ms" );
			check.True( shapeCheckMs < 50, $"the shape check took {shapeCheckMs:0.00} ms" );
			check.True( walkMs < 1000, $"the scene walk took {walkMs:0.00} ms" );
			check.True( pasteMs < 50, $"the paste request took {pasteMs:0.00} ms" );
			check.True( ticks[0] < 5000, $"the first (cold) paste tick took {ticks[0]:0} ms" );
			check.True( warm < 100, $"the slowest warm paste tick took {warm:0.00} ms" );
			check.True( lookupMs < 50, $"200 id lookups took {lookupMs:0.00} ms" );
		}
		finally
		{
			world.Clean();
		}

		if ( Show ) check.True( false, "measured: " + string.Join( ", ", numbers ) );
		return check.Result();
	}
}
