/// <summary>
/// What Blueprint's hot paths cost the host, timed with a fresh Stopwatch each: the copy RPC and the
/// Copy lane of an area copy of 500 props, the shape check that refuses a bad paste before any reading,
/// the paste request (which reads nothing), each runner tick of that paste under the default read and
/// time budgets, a scene-reference lookup by id against a walk over the whole scene, and building the
/// joint links. Budgets are generous, several times what was measured (README, Performance and limits),
/// so the test catches a path going back to scanning everything, not ordinary noise.
/// </summary>
public static class BlueprintCostTests
{
	/// <summary>
	/// Set to true while measuring: the test then returns its numbers as a failure, so tools/Test.ps1
	/// prints them. Leave it false when committing.
	/// </summary>
	public static readonly bool Show = false;

	const int Columns = 20;
	const int Rows = 25;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -11 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		var numbers = new List<string>();
		var driver = BlueprintPasteDriver.For( scene );
		try
		{
			for ( var x = 0; x < Columns; x++ )
			{
				for ( var y = 0; y < Rows; y++ ) world.Prop( new Vector3( x * 40f, y * 40f, 0f ), "blueprint_cost_prop" );
			}

			var count = Columns * Rows;

			// The copy RPC alone: it only checks, selects and answers "copying"; nothing is serialized
			// in it. The copy is made in the Copy lane, a slice of roots per step.
			var watch = System.Diagnostics.Stopwatch.StartNew();
			var copy = BlueprintHost.Hooks().Copy( new BlueprintSelection
			{
				Caller = world.Caller,
				Player = world.Player,
				Point = world.Base + new Vector3( (Columns - 1) * 20f, (Rows - 1) * 20f, 0f ),
				Area = true,
				AreaSize = Rows * 40f + 200f,
				AreaConnected = false
			} );
			var copyRpcMs = watch.Elapsed.TotalMilliseconds;
			check.Equal( null, copy.Reason, "the area copy is taken" );
			check.True( copy.Copying && copy.Total == count, $"the copy answers as copying ({copy.Count} of {copy.Total})" );
			numbers.Add( $"copy_{count}_rpc_ms={copyRpcMs:0.##}" );

			var copyJob = BlueprintCallers.For( world.Caller ).CopyJob;
			check.True( copyJob is not null, "the copy is in the lane" );
			if ( copyJob is null ) return check.Result();

			var copySteps = 0;
			var copyWorst = 0.0;
			while ( !copyJob.IsDone && copySteps++ < 4000 )
			{
				watch.Restart();
				driver.StepCopies( false );
				copyWorst = Math.Max( copyWorst, watch.Elapsed.TotalMilliseconds );
			}

			check.True( copyJob.IsDone, "the copy finishes in the lane" );
			var clip = BlueprintCallers.For( world.Caller ).Clip;
			world.LastCount = clip?.Data?.Count ?? 0;
			check.Equal( count, world.LastCount, "with every prop" );
			numbers.Add( $"copy_slices={copyJob.Slices} copy_steps={copySteps} copy_worst_step_ms={copyWorst:0.##} copy_largest_item_ms={driver.Copy.LargestItemMs:0.###}" );
			// The RPC still walks the scene once for the area selection; only the serialization is sliced.
			// Warm it is about 17 to 22 ms for 500 props (README, Known limits); a regression back to
			// serializing in the RPC costs 50 ms and more.
			check.True( copyRpcMs < 30.0, $"the copy RPC took {copyRpcMs:0.##} ms" );
			check.True( copyWorst < 100, $"the slowest copy step took {copyWorst:0.##} ms" );

			watch = System.Diagnostics.Stopwatch.StartNew();
			var shape = BlueprintShape.Read( clip.Data.Objects );
			var shapeReadMs = watch.Elapsed.TotalMilliseconds;
			watch = System.Diagnostics.Stopwatch.StartNew();
			var refused = shape.Check( new Transform( world.Base ), world.Player.WorldPosition, 10f, policy.MaxScale );
			var shapeCheckMs = watch.Elapsed.TotalMilliseconds;
			check.Equal( "blueprint.refuse.too_far", refused, "the shape check refuses a paste out of reach" );
			numbers.Add( $"shape_read_ms={shapeReadMs:0.###}" );
			numbers.Add( $"shape_check_ms={shapeCheckMs:0.###}" );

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

			// The read alone, without the request's checks: what one paste of this size costs its ticks.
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
			var slices = new List<int>();
			var guard = 0;
			while ( !job.IsDone && guard++ < 2000 )
			{
				watch = System.Diagnostics.Stopwatch.StartNew();
				driver.NewTick();
				objects.Add( driver.StepPastes() );
				ticks.Add( watch.Elapsed.TotalMilliseconds );
				items.Add( driver.Paste.LargestItemMs );
				slices.Add( driver.PreparedThisTick );
			}

			check.True( job.IsDone && !job.IsCancelled, "the paste finishes" );
			check.True( objects.Max() <= Math.Min( policy.PasteObjectsPerTick, policy.PastePerTick ), "no tick brings in more than one paste's budget" );
			// The first step compiles the runner's paths in a fresh script load (cold); the rest are warm.
			var warm = ticks.Skip( 1 ).DefaultIfEmpty( 0 ).Max();
			numbers.Add( $"ticks={ticks.Count} tick_avg_ms={ticks.Average():0.###} tick_first_ms={ticks[0]:0.###} tick_max_warm_ms={warm:0.###} largest_item_ms={items.Max():0.###} max_read_per_tick={slices.Max()}" );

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
