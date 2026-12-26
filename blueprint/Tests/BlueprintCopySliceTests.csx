using System.Text.Json.Nodes;

/// <summary>
/// A copy is made in the runner's Copy lane, not in its RPC:
/// - the copy RPC of 500 props only selects and answers Copying (Count 0 of Total) within a few
///   milliseconds, and nothing is serialized in it;
/// - the job then serializes CopySliceRoots roots a step, each step within CopyMsPerTick plus one
///   slice, walks the merged blueprint for its groups a batch at a time, and ends by holding the
///   blueprint (the same text as a copy written whole, read back the same);
/// - a welded and wired contraption with component references (as Circuit's wires hold) copies and
///   pastes whole, every joint, link and wire pointing at the pasted roots, and a cycle of any length
///   copies too;
/// - roots that became pending removal in between are dropped from their slice;
/// - one root bigger than MaxGroupObjects, which is read in one piece, refuses the copy with
///   group_too_big, and a second copy waits while one is being made;
/// - a build guard that refuses only the last prop it is asked about still refuses the whole copy.
/// </summary>
public static class BlueprintCopySliceTests
{
	const int Columns = 20;
	const int Rows = 25;

	/// <summary>
	/// Set to true while measuring: the test then returns its numbers as a failure. Leave it false.
	/// </summary>
	public static readonly bool Show = false;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 12 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		var numbers = new List<string>();
		try
		{
			try { Rpc( check, world, policy, scene, numbers ); }
			catch ( Exception e ) { check.True( false, "SECTION Rpc threw: " + e.Message ); }
			try { Wired( check, world, policy ); }
			catch ( Exception e ) { check.True( false, "SECTION Wired threw: " + e.Message ); }
			try { Pending( check, world, scene ); }
			catch ( Exception e ) { check.True( false, "SECTION Pending threw: " + e.Message ); }
			try { TooBig( check, world, scene ); }
			catch ( Exception e ) { check.True( false, "SECTION TooBig threw: " + e.Message ); }
			try { OneAtATime( check, world, scene ); }
			catch ( Exception e ) { check.True( false, "SECTION OneAtATime threw: " + e.Message ); }
			try { LastRefused( check, world, scene ); }
			catch ( Exception e ) { check.True( false, "SECTION LastRefused threw: " + e.Message ); }
		}
		finally
		{
			world.Clean();
			BlueprintRemoval.Flush();
		}

		if ( Show ) check.True( false, "measured: " + string.Join( ", ", numbers ) );
		return check.Result();
	}

	// 500 props: the RPC answers "copying" quickly, the lane serializes CopySliceRoots a step.
	static void Rpc( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene, List<string> numbers )
	{
		for ( var x = 0; x < Columns; x++ )
		{
			for ( var y = 0; y < Rows; y++ ) world.Prop( new Vector3( x * 40f, y * -40f, 0f ), "blueprint_slice_prop" );
		}

		var count = Columns * Rows;
		var watch = System.Diagnostics.Stopwatch.StartNew();
		var result = BlueprintHost.Hooks().Copy( new BlueprintSelection
		{
			Caller = world.Caller,
			Player = world.Player,
			Point = world.Base + new Vector3( (Columns - 1) * 20f, (Rows - 1) * -20f, 0f ),
			Area = true,
			AreaSize = Rows * 40f + 200f,
			AreaConnected = false
		} );
		var rpcMs = watch.Elapsed.TotalMilliseconds;
		check.Equal( null, result.Reason, "the area copy is taken" );
		check.True( result.Copying, "the copy answers as copying" );
		check.Equal( 0, result.Count, "nothing serialized in the request" );
		check.Equal( count, result.Total, "it says how many it will make" );
		// The RPC still walks the scene once for the area selection; only the serialization is sliced.
		// Warm it is about 17 to 22 ms for 500 props (README, Known limits); a regression back to
		// serializing in the RPC costs 50 ms and more.
		check.True( rpcMs < 30.0, $"the copy RPC took {rpcMs:0.##} ms" );
		numbers.Add( $"rpc_{count}_ms={rpcMs:0.##}" );

		var session = BlueprintCallers.For( world.Caller );
		var job = session.CopyJob;
		check.True( job is not null && !job.IsDone, "the copy is in the lane" );
		if ( job is null ) return;

		// No blueprint is held while it is being made.
		check.True( session.Clip is null, "nothing is held yet" );

		var driver = BlueprintPasteDriver.For( scene );
		var steps = 0;
		var worst = 0.0;
		var over = 0;
		var worstPhase = "none";
		var biggest = 0;
		while ( !job.IsDone && steps++ < 4000 )
		{
			var phase = job.Phase;
			watch.Restart();
			var serialized = driver.StepCopies( false );
			var took = watch.Elapsed.TotalMilliseconds;
			// One call may run several items: the phase it began in and the one it left the job in.
			if ( took > worst ) worstPhase = phase + " to " + job.Phase;
			worst = Math.Max( worst, took );
			biggest = Math.Max( biggest, serialized );
			if ( serialized > policy.CopySliceRoots ) over++;
			if ( !driver.Copy.Within( 1.0 ) ) over++;
		}

		check.True( job.IsDone, "the copy finishes in the lane" );
		check.Equal( count, job.Done, "every root was serialized" );
		check.True( over == 0, $"every step serializes at most CopySliceRoots within its time ({over} over)" );
		check.True( job.Slices >= count / policy.CopySliceRoots, $"the copy was made in slices ({job.Slices})" );
		check.True( worst < 100, $"the slowest step took {worst:0.##} ms, {worstPhase}" );
		numbers.Add( $"slices={job.Slices} steps={steps} worst_step_ms={worst:0.##} largest_item_ms={driver.Copy.LargestItemMs:0.###} per_step={biggest}" );

		// The held blueprint is the finished copy, and reads back as one written whole would.
		var data = session.Clip?.Data;
		check.True( data is not null, "the finished copy is held" );
		if ( data is null ) return;
		check.Equal( count, data.Count, "with every prop" );
		var readBack = BlueprintData.Read( data.Text );
		check.True( readBack is not null, "its text reads back as a blueprint" );
		check.Equal( data.TotalObjects, readBack is null ? -1 : readBack.TotalObjects, "the text holds the same objects" );
		check.True( data.Text.Length > 100000, $"a {count}-prop copy is real text ({data.Text.Length} characters)" );

		// Compare the sliced cache before any paste with the one-shot read of the saved copy.
		check.True( session.Clip.HasShape, "the copy lane populated the shape before first paste" );
		if ( readBack is null ) return;
		var cached = session.Clip.Shape;
		var whole = BlueprintShape.Read( readBack.Objects );
		check.Equal( whole.Roots, cached.Roots, "all slices contribute their roots" );
		check.Equal( whole.Count, cached.Count, "all transforms are retained" );
		var placement = new Transform( world.Base );
		check.Equal( "blueprint.refuse.too_large", cached.Check( placement, world.Base, 10000f, 0.5f ), "cached bounds honor a tightened scale" );
		check.Equal( "blueprint.refuse.too_far", cached.Check( placement, world.Base, 1f, 10f ), "cached bounds honor a tightened reach" );
		check.Equal( null, cached.Check( placement, world.Base, 10000f, 10f ), "the whole copy fits within generous bounds" );
		foreach ( var distance in new[] { 1f, 10000f } )
		{
			foreach ( var scale in new[] { 0.5f, 10f } )
			{
				check.Equal( whole.Check( placement, world.Base, distance, scale ),
					cached.Check( placement, world.Base, distance, scale ), "sliced reach and scale checks match the saved copy" );
			}
		}
		check.True( cached == session.Clip.Shape, "the clip reuses its shape across checks" );
	}

	// A welded and wired contraption with component references copies through the lane and pastes whole.
	static void Wired( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy )
	{
		// The weld chain plus a link three back makes one component of the first twelve roots that is
		// bigger than MaxGroupObjects; this test checks that references survive a sliced copy, not the
		// cap (BlueprintGroupCapTests does), so it lifts the cap.
		policy.MaxGroupObjects = 0;

		var roots = new List<GameObject>();
		for ( var i = 0; i < 12; i++ ) roots.Add( world.Prop( new Vector3( i * 60f, -600f, 0f ), "wired_copy_prop" ) );
		for ( var i = 1; i < roots.Count; i++ ) world.Weld( roots[i], roots[i - 1] );

		for ( var i = 3; i < roots.Count; i += 3 )
		{
			var pair = world.Link( roots[i], roots[i - 3] );
			var source = roots[i - 3].GetComponent<BlueprintTestGadget>() ?? roots[i - 3].AddComponent<BlueprintTestGadget>();
			var target = roots[i].GetComponent<BlueprintTestGadget>() ?? roots[i].AddComponent<BlueprintTestGadget>();
			target.Source = source;
			target.Target = roots[i - 3];
			target.Wires = new List<BlueprintTestWire> { new BlueprintTestWire { Input = "in", Source = source, Link = pair[1] } };
		}

		check.Equal( null, world.Copy( roots[0] ), "the wired contraption copies through the lane" );
		check.True( world.LastCopyRefusal is null, "the wired copy is not refused: " + (world.LastCopyRefusal ?? "none") );
		check.Equal( roots.Count, world.LastCount, "with every prop" );

		var pasted = world.PasteNow( new Vector3( 0f, -600f, 500f ) );
		policy.MaxGroupObjects = 24;
		check.Equal( roots.Count, pasted.Count, "every root is pasted" );
		if ( pasted.Count != roots.Count ) return;

		var held = new HashSet<GameObject>( pasted );
		var joints = pasted.SelectMany( x => x.GetComponentsInChildren<FixedJoint>( true, true ) ).ToList();
		check.Equal( roots.Count - 1, joints.Count, "every weld is pasted" );
		check.True( joints.All( x => x.Body.IsValid() && held.Contains( x.Body.Root ) ), "every weld joins pasted roots" );

		var links = pasted.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
		check.True( links.All( x => x.Body.IsValid() && held.Contains( x.Body.Root ) ), "every link points at pasted roots" );

		var gadgets = pasted.Select( x => x.GetComponent<BlueprintTestGadget>( true ) ).Where( x => x.IsValid() && x.Source.IsValid() ).ToList();
		check.Equal( 3, gadgets.Count, "every wire survived the sliced copy and the paste" );
		check.True( gadgets.All( x => held.Contains( x.Source.GameObject.Root ) ), "every component reference points at a pasted root" );
		check.True( gadgets.All( x => x.Wires is { Count: > 0 } && held.Contains( x.Wires[0].Source.GameObject.Root ) ), "every wire entry points at a pasted root" );
		check.True( gadgets.All( x => held.Contains( x.Target.Root ) ), "every object reference points at a pasted root" );
	}

	// Roots that became pending removal while the copy was in the lane are dropped from their slice.
	static void Pending( BlueprintCheck check, BlueprintTestWorld world, Scene scene )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < 10; i++ ) roots.Add( world.Prop( new Vector3( i * 60f, -2400f, 0f ), "pending_copy_prop" ) );

		var result = BlueprintHost.Hooks().Copy( new BlueprintSelection
		{
			Caller = world.Caller,
			Player = world.Player,
			Point = world.Base + new Vector3( 4 * 60f, -2400f, 0f ),
			Area = true,
			AreaSize = 700f,
			AreaConnected = false
		} );
		check.Equal( null, result.Reason, "the area copies" );
		check.Equal( roots.Count, result.Total, "it starts with every prop" );

		// Three of them are undone while the copy is still being made.
		var going = roots.Skip( 3 ).Take( 3 ).ToList();
		BlueprintRemoval.Take( going, world.Caller.Id, null, 64 );
		check.True( going.All( x => BlueprintRemoval.IsPending( x ) ), "three roots are on their way out" );

		var driver = BlueprintPasteDriver.For( scene );
		var job = BlueprintCallers.For( world.Caller ).CopyJob;
		var guard = 0;
		while ( job is not null && !job.IsDone && guard++ < 500 ) driver.StepCopies( false );

		check.True( job is not null && job.IsDone, "the copy finishes" );
		check.True( world.LastCopyRefusal is null, "the pending copy is not refused: " + (world.LastCopyRefusal ?? "none") );
		var data = BlueprintCallers.For( world.Caller ).Clip?.Data;
		check.Equal( roots.Count - 3, data?.Count ?? 0, "the pending roots are left out" );

		var pasted = world.PasteNow( new Vector3( 0f, -2400f, 500f ) );
		check.Equal( roots.Count - 3, pasted.Count, "only the kept roots paste" );
		check.True( pasted.All( x => !going.Contains( x ) ), "none of them is a pending root" );
	}

	// A long cycle is held; one root bigger than MaxGroupObjects refuses the copy in the lane.
	static void TooBig( BlueprintCheck check, BlueprintTestWorld world, Scene scene )
	{
		var session = BlueprintCallers.For( world.Caller );
		var heldText = session.Clip?.Data?.Text;
		var driver = BlueprintPasteDriver.For( scene );

		// A cycle of 25 linked roots: every one refers to the next, so it is one component.
		var cycle = new List<GameObject>();
		for ( var i = 0; i < 25; i++ ) cycle.Add( world.Prop( new Vector3( i * 60f, -4200f, 0f ), "cycle_copy_prop" ) );
		for ( var i = 0; i < cycle.Count; i++ ) world.Link( cycle[i], cycle[(i + 1) % cycle.Count] );

		var refused = BlueprintHost.Hooks().Copy( new BlueprintSelection
		{
			Caller = world.Caller,
			Player = world.Player,
			Point = world.Base + new Vector3( 12 * 60f, -4200f, 0f ),
			Area = true,
			AreaSize = 2000f,
			AreaConnected = false
		} );
		check.Equal( null, refused.Reason, "the cycle is taken by the request" );
		var job = session.CopyJob;
		var guard = 0;
		while ( job is not null && !job.IsDone && guard++ < 500 ) driver.StepCopies( false );

		check.True( job is not null && job.IsDone, "the copy ends in the lane" );
		check.True( session.Clip?.Data?.Count == 25 && session.Clip.Data.Text != heldText, "the cycle of 25 is held" );
		heldText = session.Clip?.Data?.Text;
		BlueprintPolicy.Current().MaxGroupObjects = 24;

		// One root with more children than the cap is refused during the walk, without walking them all.
		var big = world.Prop( new Vector3( 0f, -4800f, 0f ), "big_root_copy_prop" );
		for ( var i = 0; i < 30; i++ ) new GameObject( big, false, "big_root_child" );
		check.Equal( null, world.Copy( big ), "the request takes the big root" );
		guard = 0;
		while ( session.CopyJob is not null && !session.CopyJob.IsDone && guard++ < 500 ) driver.StepCopies( false );
		check.True( session.CopyJob is null, "the copy of the big root ends" );
		check.Equal( heldText, session.Clip?.Data?.Text, "and is refused too: one root past the cap can't be split" );
	}

	// The request asks the guard only about an aimed target, so an area copy's objects are asked in the
	// lane. Refusing the one asked last still ends the whole copy, and nothing copied is held.
	static void LastRefused( BlueprintCheck check, BlueprintTestWorld world, Scene scene )
	{
		const int Count = 40;
		var roots = new HashSet<GameObject>();
		// A small block of its own: a long row makes an area box that reaches other sections' props.
		for ( var i = 0; i < Count; i++ ) roots.Add( world.Prop( new Vector3( (i % 8) * 60f, -7200f - (i / 8) * 60f, 0f ), "last_refused_copy_prop" ) );

		var session = BlueprintCallers.For( world.Caller );
		var heldText = session.Clip?.Data?.Text;
		var asked = new HashSet<GameObject>();
		var priorGuard = BlueprintBuildGuard.Current();
		try
		{
			// Ownership allows everything here: only the guard says no, to the last object it is asked about.
			BlueprintBuildGuard.Install( ( Connection caller, GameObject target, bool duplicate ) =>
				!roots.Contains( target ) || !asked.Add( target ) || asked.Count < Count );

			var result = BlueprintHost.Hooks().Copy( new BlueprintSelection
			{
				Caller = world.Caller,
				Player = world.Player,
				Point = world.Base + new Vector3( 210f, -7320f, 0f ),
				Area = true,
				AreaSize = 600f,
				AreaConnected = false
			} );
			check.Equal( null, result.Reason, "the request takes the area" );
			check.Equal( Count, result.Total, "with every prop" );
			check.Equal( 0, asked.Count, "the request asks the guard about none of them" );

			var driver = BlueprintPasteDriver.For( scene );
			var job = session.CopyJob;
			var guard = 0;
			while ( job is not null && !job.IsDone && guard++ < 500 ) driver.StepCopies( false );

			check.Equal( Count, asked.Count, "every prop was asked" );
			check.Equal( "blueprint.refuse.not_yours", job?.Refusal, "the last refusal stops the copy" );
			check.Equal( heldText, session.Clip?.Data?.Text, "nothing of it is held" );
		}
		finally { BlueprintBuildGuard.Install( priorGuard ); }
	}

	// A second copy waits while the first is still being made.
	static void OneAtATime( BlueprintCheck check, BlueprintTestWorld world, Scene scene )
	{
		var a = world.Prop( new Vector3( 0f, -6000f, 0f ), "twice_copy_a" );
		var b = world.Prop( new Vector3( 60f, -6000f, 0f ), "twice_copy_b" );
		world.Link( a, b );

		check.Equal( null, BlueprintHost.Hooks().Copy( new BlueprintSelection { Caller = world.Caller, Target = a, Point = a.WorldPosition } ).Reason, "the first copy starts" );
		var session = BlueprintCallers.For( world.Caller );
		check.True( session.CopyJob is not null && !session.CopyJob.IsDone, "it is in the lane" );
		check.Equal( "blueprint.refuse.downloading", BlueprintHost.Hooks().Copy( new BlueprintSelection { Caller = world.Caller, Target = b, Point = b.WorldPosition } ).Reason, "a second copy waits" );

		var driver = BlueprintPasteDriver.For( scene );
		var guard = 0;
		while ( session.CopyJob is not null && !session.CopyJob.IsDone && guard++ < 100 ) driver.StepCopies( false );
		check.True( session.CopyJob is null, "the finished copy frees its slot" );
		check.Equal( null, BlueprintHost.Hooks().Copy( new BlueprintSelection { Caller = world.Caller, Target = a, Point = a.WorldPosition } ).Reason, "and another copy can start" );
		guard = 0;
		while ( session.CopyJob is not null && !session.CopyJob.IsDone && guard++ < 100 ) driver.StepCopies( false );
	}
}
