/// <summary>
/// Reading a paste is sliced: its roots are split into strongly connected components in reference order
/// (a component another one refers to first), consecutive components are packed into read slices of at
/// most ReadSliceObjects objects, so a reference to another slice points at a root read earlier, and the
/// slices are read a few per tick within PrepareObjectsPerTick (the request itself reads nothing). A
/// 500-prop paste of loose props never reads more than the budget in a tick. The tick's read budget
/// starts over only at a fixed tick, not with a new frame. The server's read rate and each player's read
/// allowance hold even for the first read of a tick, and roots linked to another root are re-sent once
/// the paste is in.
/// </summary>
public static class BlueprintReadSliceTests
{
	const int Columns = 25;
	const int Rows = 20;

	// Generous: a tick reading 16 props was measured at about 10 ms; this catches a tick reading everything.
	const double TickBudgetMs = 150;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -12 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		try
		{
			Groups( check, world );
			Linked( check, world, policy, scene );
			Ledger( check, world, policy, scene );
			Allowances( check, world, policy, scene );
			Big( check, world, policy, scene );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}

	// Linked and welded roots are one group each; a loose prop is its own.
	static void Groups( BlueprintCheck check, BlueprintTestWorld world )
	{
		var a = world.Prop( Vector3.Zero );
		var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
		var c = world.Prop( new Vector3( 120f, 0f, 0f ) );
		var d = world.Prop( new Vector3( 180f, 0f, 0f ) );
		var e = world.Prop( new Vector3( 240f, 0f, 0f ) );
		world.Link( a, b );
		world.Weld( d, e );

		var origin = new Transform( a.WorldPosition );
		var roots = new List<GameObject> { a, b, c, d, e };
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, origin ), origin ) );
		check.True( data is not null && data.Count == 5, "five roots copy" );
		if ( data is null ) return;

		var clusters = BlueprintClusters.Find( data.Objects );
		check.Equal( 4, clusters.Groups.Count, "four components: the linked pair, the loose prop and each end of the weld" );
		check.Equal( data.TotalObjects, clusters.Sizes.Sum(), "sizes count every object" );
		check.True( clusters.Groups.All( x => x.SequenceEqual( x.OrderBy( i => i ) ) ), "each component in blueprint order" );
		check.Equal( clusters.Groups.Max( x => x.Sum( i => clusters.Sizes[i] ) ), clusters.Largest, "the largest component's cost" );
		check.True( clusters.Groups[0].SequenceEqual( new[] { 0, 1 } ), "the linked pair is one component (they refer to each other)" );
		check.True( clusters.Groups[2].SequenceEqual( new[] { 4 } ) && clusters.Groups[3].SequenceEqual( new[] { 3 } ), "the weld's anchor is read before the root holding the joint" );
		var ids = BlueprintSanitizer.CollectIds( data.Objects );
		check.True( ids.SequenceEqual( clusters.Ids ), "the walk collects the same ids as the sanitizer" );

		foreach ( var go in roots ) go.Destroy();
	}

	// A linked pair is read in one batch even over the budget, so the pasted link points at the pasted
	// partner; a loose prop after it waits for the next tick; both linked roots are re-sent at the end.
	static void Linked( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene )
	{
		var a = world.Prop( new Vector3( 0f, 200f, 0f ) );
		var b = world.Prop( new Vector3( 60f, 200f, 0f ) );
		var c = world.Prop( new Vector3( 120f, 200f, 0f ) );
		world.Link( a, b );
		check.Equal( null, world.CopyArea( new Vector3( 60f, 200f, 0f ), 300f, false ), "the pair and a loose prop copy" );
		check.Equal( 3, world.LastCount, "three roots" );

		policy.PrepareObjectsPerTick = 1;
		var driver = BlueprintPasteDriver.For( scene );
		driver.NewTick();
		check.Equal( null, world.Paste( new Vector3( 0f, 0f, 400f ) ), "the paste starts" );
		var job = BlueprintCallers.For( world.Caller ).Job;
		check.True( job is { IsReading: false, ReadObjects: 0 }, "the request reads nothing" );
		if ( job is null ) return;

		driver.NewTick();
		driver.StepPastes();
		check.True( job.IsReading, "the next step reads part of it" );
		if ( job is null ) return;

		world.Track( job.Roots );
		check.True( job.ReadObjects < job.TotalObjects, $"not all of it: {job.ReadObjects} of {job.TotalObjects}" );
		check.True( job.Roots.All( x => !x.Enabled && !x.Network.Active ), "read roots wait switched off and off the network" );

		var guard = 0;
		while ( !job.IsPrepared && !job.IsDone && guard++ < 10 )
		{
			driver.NewTick();
			driver.StepPastes();
			world.Track( job.Roots );
		}

		check.True( job.IsPrepared, "the rest is read on later ticks (read=" + job.ReadObjects + " walked=" + (job.Clusters?.Walked ?? -1) + " prepared=" + driver.PreparedThisTick + " done=" + job.IsDone + " cancelled=" + job.IsCancelled + " refusal=" + (job.Refusal ?? "none") + " groups=" + (job.Clusters?.Groups.Count ?? -1) + " tooBig=" + (job.Clusters?.TooBig ?? false) + " largest=" + (job.Clusters?.IsComplete == true ? job.Clusters.Largest : -1) + ")" );
		check.Equal( 3, job.Roots.Count, "every root is read" );
		job.RunToEnd();
		world.Track( job.Roots );

		var links = job.Roots.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
		check.Equal( 2, links.Count, "both link ends came along" );
		check.True( links.All( x => x.Body.IsValid() && job.Roots.Contains( x.Body.Root ) && x.Body.Root != x.GameObject.Root ), "each pasted link points at the pasted partner" );

		var linkedRoots = links.Select( x => x.GameObject.Root ).Distinct().ToList();
		check.True( linkedRoots.All( x => job.RefreshTargets.Contains( x ) ), "the linked roots are re-sent once the paste is in" );
		check.Equal( linkedRoots.Count, job.RefreshTargets.Count( x => linkedRoots.Contains( x ) ), "each once" );
		check.True( job.Roots.Where( x => !linkedRoots.Contains( x ) ).All( x => !job.RefreshTargets.Contains( x ) ), "the loose prop isn't" );

		foreach ( var go in new[] { a, b, c } ) go.Destroy();
		policy.PrepareObjectsPerTick = 0;
	}

	// The read budget belongs to the fixed tick: a new frame (a later Time.Now) doesn't start it over.
	static void Ledger( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene )
	{
		policy.PrepareObjectsPerTick = 3;
		var driver = BlueprintPasteDriver.For( scene );
		driver.NewTick();
		check.True( driver.TryReserve( 4 ), "the first read of a tick goes ahead, whatever its size" );
		using ( Time.Scope( Time.Now + 1.0, 0.01 ) )
		{
			check.True( !driver.TryReserve( 4 ), "a read in a later frame of the same tick doesn't" );
		}

		driver.NewTick();
		check.True( driver.TryReserve( 4 ), "the next fixed tick starts the budget over" );
		policy.PrepareObjectsPerTick = 0;
	}

	// The server's read rate and the player's allowance hold for every read.
	static void Allowances( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene )
	{
		BlueprintPasteDriver.StopAll( scene );
		policy.ServerReadObjectsPerSecond = 10;
		policy.MaxTotalObjects = 10;
		var driver = BlueprintPasteDriver.For( scene );
		driver.NewTick();
		check.True( driver.TryReserve( 8 ), "the server's read rate starts full" );
		driver.NewTick();
		check.True( !driver.TryReserve( 8 ), "a first read of the next tick waits once the rate is spent" );
		policy.ServerReadObjectsPerSecond = 0;
		policy.MaxTotalObjects = 2000;

		var a = world.Prop( new Vector3( 0f, 400f, 0f ) );
		var b = world.Prop( new Vector3( 60f, 400f, 0f ) );
		world.Link( a, b );
		check.Equal( null, world.Copy( a ), "the pair copies" );

		policy.ReadObjectsPerMinute = 5;
		check.Equal( null, world.Paste( new Vector3( 0f, 0f, 700f ) ), "a paste within the allowance" );
		world.RunPaste();
		check.Equal( "blueprint.refuse.cooldown", world.Paste( new Vector3( 0f, 0f, 900f ) ), "the next one is over what is left" );

		BlueprintCallers.Forget( world.Caller );
		check.Equal( null, world.Copy( a ), "the pair copies again" );
		policy.ReadObjectsPerMinute = 3;
		check.Equal( null, world.Paste( new Vector3( 0f, 0f, 1100f ) ), "a blueprint bigger than the whole allowance pastes once it is full" );
		world.RunPaste();
		policy.ReadObjectsPerMinute = 0;

		a.Destroy();
		b.Destroy();
	}

	// 500 loose props: the request reads nothing, every tick reads at most the budget, and each tick stays cheap.
	static void Big( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene )
	{
		var corner = new Vector3( -500f, 600f, 0f );
		for ( var x = 0; x < Columns; x++ )
		{
			for ( var y = 0; y < Rows; y++ ) world.Prop( corner + new Vector3( x * 40f, y * 40f, 0f ), "blueprint_slice_prop" );
		}

		var count = Columns * Rows;
		var centre = corner + new Vector3( (Columns - 1) * 20f, (Rows - 1) * 20f, 0f );
		check.Equal( null, world.CopyArea( centre, Columns * 40f + 100f, false ), "the area copy works" );
		check.Equal( count, world.LastCount, "with every prop" );

		policy.PrepareObjectsPerTick = 16;
		BlueprintPasteDriver.StopAll( scene );
		var driver = BlueprintPasteDriver.For( scene );
		driver.NewTick();
		var watch = System.Diagnostics.Stopwatch.StartNew();
		check.Equal( null, world.Paste( new Vector3( 0f, 3000f, 500f ) ), "the paste starts" );
		var requestMs = watch.Elapsed.TotalMilliseconds;
		var job = BlueprintCallers.For( world.Caller ).Job;
		check.True( job is not null, "it runs" );
		if ( job is null ) return;

		world.Track( job.Roots );
		check.Equal( 0, job.ReadObjects, "the request reads nothing" );
		check.True( requestMs < TickBudgetMs, $"the request took {requestMs:0} ms" );

		var reads = new List<int>();
		var ticks = new List<double>();
		var guard = 0;
		while ( !job.IsDone && guard++ < 2000 )
		{
			watch = System.Diagnostics.Stopwatch.StartNew();
			driver.Tick();
			ticks.Add( watch.Elapsed.TotalMilliseconds );
			reads.Add( driver.PreparedThisTick );
			world.Track( job.Roots );
		}

		check.True( job.IsDone && !job.IsCancelled, "the paste finishes" );
		check.True( BlueprintCallers.For( world.Caller ).Clip.Clusters.IsComplete, "the held blueprint keeps its groups for the next paste" );
		check.Equal( count, job.Roots.Count( x => x.IsValid() && x.Enabled ), "every prop is in (read=" + job.ReadObjects + " spawned=" + job.Spawned + " roots=" + job.Roots.Count + " valid=" + job.Roots.Count( x => x.IsValid() ) + " groups=" + (job.Clusters?.Groups.Count ?? -1) + " walked=" + (job.Clusters?.Walked ?? -1) + " total=" + job.TotalObjects + " prepared=" + job.IsPrepared + " done=" + job.IsDone + " refusal=" + (job.Refusal ?? "none") + ")" );
		check.True( reads.Max() <= 16, $"no tick reads more than the budget: {reads.Max()}" );
		check.True( reads.Count( x => x > 0 ) >= (count - 16) / 16, $"the reading is spread over ticks: {reads.Count( x => x > 0 )}" );
		check.True( ticks.Max() < TickBudgetMs, $"the slowest tick took {ticks.Max():0} ms" );
		policy.PrepareObjectsPerTick = 0;
	}
}
