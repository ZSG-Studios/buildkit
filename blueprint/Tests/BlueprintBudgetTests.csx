/// <summary>
/// The Paste lane holds many players' pastes to a fixed time per step and serves them in turns by owner.
/// Eight simulated owners each queue a 20-root paste below the request layer:
/// - with a driven clock (each item costs 0.2 ms), every step stays within PasteMsPerTick plus one item,
///   and every owner gets its first read within ceil(8 / turns per step) + 1 steps;
/// - an owner with three pastes gets one turn per round, not three;
/// - a catch-up step (the engine's second step in one frame) runs no paste and no removal item;
/// - on the real clock, every step of all eight pastes to the end stays within its limit plus its
///   largest item (Within( 0.25 )).
/// </summary>
public static class BlueprintBudgetTests
{
	const int Owners = 8;
	const int Roots = 20;

	/// <summary>
	/// Set to true while measuring: the test then returns its numbers as a failure. Leave it false.
	/// </summary>
	public static readonly bool Show = false;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 11 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		var jobs = new List<BlueprintPasteJob>();
		var numbers = new List<string>();
		var now = 0.0;
		try
		{
			var props = new List<GameObject>();
			for ( var i = 0; i < Roots; i++ ) props.Add( world.Prop( new Vector3( (i % 5) * 60f, (i / 5) * 60f, 0f ), "budget_prop" ) );
			var origin = new Transform( props[0].WorldPosition );
			var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( props, origin ), origin ) );
			check.True( data is not null && data.Count == Roots, "a 20-root blueprint" );
			if ( data is null ) return check.Result();

			// Walked for its groups beforehand, as a held blueprint is after its first paste: every turn reads.
			var clusters = BlueprintClusters.Find( data.Objects );

			// The time lane binds, not the read count. The driven clock moves 0.2 ms each time it is read, so
			// each item (read at its start and its end) costs 0.2 ms.
			policy.PasteMsPerTick = 1.5;
			policy.PrepareObjectsPerTick = 0;
			BlueprintClock.State().Override = () =>
			{
				now += 0.2;
				return now;
			};

			var driver = BlueprintPasteDriver.For( scene );
			var owners = new List<Guid>();
			for ( var i = 0; i < Owners; i++ )
			{
				var owner = Guid.NewGuid();
				BlueprintOwners.State().Simulated.Add( owner );
				owners.Add( owner );
				var job = Job( world, data, clusters, owner, i );
				driver.Enqueue( job );
				jobs.Add( job );
			}

			// First reads: eight owners, eight one-slice reads per 1.5 ms step at 0.2 ms each (a slice now
			// packs up to ReadSliceObjects of the loose roots, but the item cost is what the clock says).
			var firstRead = new int[Owners];
			var turns = new List<int>();
			var withinAll = true;
			for ( var step = 1; step <= 4; step++ )
			{
				driver.NewTick();
				driver.StepPastes();
				turns.Add( driver.TurnsThisStep );
				if ( !driver.Paste.Within( 0 ) ) withinAll = false;
				for ( var i = 0; i < Owners; i++ )
				{
					if ( firstRead[i] == 0 && jobs[i].ReadObjects > 0 ) firstRead[i] = step;
				}
			}

			var perStep = Math.Max( 1, turns[0] );
			var bound = (Owners + perStep - 1) / perStep + 1;
			check.True( withinAll, "every driven step stays within its limit plus one item" );
			check.True( turns[0] >= 2, $"a step runs several items within its time ({turns[0]})" );
			check.True( firstRead.All( x => x > 0 && x <= bound ), $"every owner reads within {bound} steps: {string.Join( ",", firstRead )}" );
			numbers.Add( $"turns_per_step={string.Join( ",", turns )} first_read_steps={string.Join( ",", firstRead )}" );

			// A catch-up step does nothing in the Paste and Removal lanes.
			var progress = jobs.Sum( x => x.ReadProgress + x.Spawned );
			driver.NewTick();
			driver.StepPastes( true );
			check.Equal( 0, driver.TurnsThisStep, "a catch-up step runs no paste item" );
			check.True( driver.Paste.Skipped, "its Paste lane is skipped" );
			check.Equal( progress, jobs.Sum( x => x.ReadProgress + x.Spawned ), "and nothing moves" );
			var doomed = new List<GameObject>();
			for ( var i = 0; i < 3; i++ ) doomed.Add( new GameObject( true, "budget_doomed" ) );
			world.Track( doomed );
			BlueprintRemoval.Take( doomed, owners[0], null, 64 );
			check.Equal( 0, driver.StepRemoval( true ), "a catch-up step removes nothing" );
			check.Equal( 3, BlueprintRemoval.Queue().PendingCount, "the queue still holds its roots" );
			check.True( driver.StepRemoval( false ) > 0, "the next ordinary step does" );

			// An owner with three pastes gets one turn per round, like everyone else.
			BlueprintPasteDriver.StopAll( scene );
			driver = BlueprintPasteDriver.For( scene );
			var greedy = owners[0];
			var a = Job( world, data, clusters, greedy, 10 );
			var b = Job( world, data, clusters, greedy, 11 );
			var c = Job( world, data, clusters, greedy, 12 );
			var other1 = Job( world, data, clusters, owners[1], 13 );
			var other2 = Job( world, data, clusters, owners[2], 14 );
			jobs.AddRange( new[] { a, b, c, other1, other2 } );
			foreach ( var job in new[] { a, b, c, other1, other2 } ) driver.Enqueue( job );

			// Three items of time per step (0, 0.2 and 0.4 ms spent before each): one round of three owners.
			// A read turn reads one slice now, so "one item" is ReadObjects > 0, not one root.
			policy.PasteMsPerTick = 0.5;
			driver.NewTick();
			driver.StepPastes();
			var greedyReads = (a.ReadObjects > 0 ? 1 : 0) + (b.ReadObjects > 0 ? 1 : 0) + (c.ReadObjects > 0 ? 1 : 0);
			check.Equal( 3, driver.TurnsThisStep, "three turns fit the step" );
			check.Equal( 1, greedyReads, "the owner with three pastes got one of them" );
			check.True( other1.ReadObjects > 0 && other2.ReadObjects > 0, "each other owner got one" );

			// Real clock: every paste to the end, each step within its limit plus its largest item.
			BlueprintClock.State().Override = null;
			BlueprintPasteDriver.StopAll( scene );
			driver = BlueprintPasteDriver.For( scene );
			policy.PasteMsPerTick = 1.5;
			policy.PrepareObjectsPerTick = 8;
			var real = new List<BlueprintPasteJob>();
			for ( var i = 0; i < Owners; i++ )
			{
				var job = Job( world, data, clusters, owners[i], 20 + i );
				driver.Enqueue( job );
				real.Add( job );
			}

			jobs.AddRange( real );
			var steps = 0;
			var over = 0;
			var worst = 0.0;
			var largest = 0.0;
			var watch = System.Diagnostics.Stopwatch.StartNew();
			while ( real.Any( x => !x.IsDone ) && steps++ < 2000 )
			{
				driver.NewTick();
				watch.Restart();
				driver.StepPastes();
				worst = Math.Max( worst, watch.Elapsed.TotalMilliseconds );
				largest = Math.Max( largest, driver.Paste.LargestItemMs );
				if ( !driver.Paste.Within( 0.25 ) ) over++;
			}

			check.True( real.All( x => x.IsDone && !x.IsCancelled ), "every paste finishes" );
			check.Equal( 0, over, "every real step stays within its limit plus its largest item" );
			numbers.Add( $"real_steps={steps} worst_step_ms={worst:0.###} largest_item_ms={largest:0.###}" );
		}
		finally
		{
			BlueprintClock.State().Override = null;
			foreach ( var job in jobs ) world.Track( job.Roots );
			world.Clean();
			BlueprintOwners.Clear();
		}

		if ( Show ) check.True( false, "measured: " + string.Join( ", ", numbers ) );
		return check.Result();
	}

	// A paste of the blueprint for a simulated owner, in its own spot of the lane.
	static BlueprintPasteJob Job( BlueprintTestWorld world, BlueprintData data, BlueprintClusters clusters, Guid owner, int slot )
	{
		var at = new Transform( world.Base + new Vector3( (slot % 6) * 400f - 1000f, (slot / 6) * 400f - 600f, 400f ) );
		return new BlueprintPasteJob( Game.ActiveScene, null, data, at, true, true ) { OwnerId = owner, Clusters = clusters };
	}
}
