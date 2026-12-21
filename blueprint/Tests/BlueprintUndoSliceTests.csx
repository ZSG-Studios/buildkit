/// <summary>
/// A big paste's undo doesn't destroy everything in one frame. A 200-root paste (frozen props) is undone
/// through Sandbox's undo:
/// - its history entry goes at once (OnUndone once, the hidden bundle in it), and the undo call is cheap;
/// - every root left is NotSaved and disabled at once, waiting in the removal queue;
/// - each step of the Removal lane stays within its limit plus one root and removes at most
///   RemoveObjectsPerTick objects, and all are gone within the predicted steps;
/// - the next undo, in the same step, reaches the older entry (a small paste made before it).
/// UndoMidPaste: a 40-root paste undone while it comes in never switches on a root it hadn't brought in,
/// and ends cancelled.
/// </summary>
public static class BlueprintUndoSliceTests
{
	const int Count = 200;

	/// <summary>
	/// Set to true while measuring: the test then returns its numbers as a failure. Leave it false.
	/// </summary>
	public static readonly bool Show = false;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 10 );
		var policy = BlueprintPolicy.Current();
		var numbers = new List<string>();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "blueprint_test_undo_slice_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		var listenerObject = new GameObject( true, "blueprint_test_undo_slice_listener" );
		var listener = listenerObject.AddComponent<BlueprintTestUndoListener>();
		try
		{
			Big( check, world, policy, tool, listener, numbers );
			MidPaste( check, world, policy, tool );
		}
		finally
		{
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
			world.Clean();
		}

		if ( Show ) check.True( false, "measured: " + string.Join( ", ", numbers ) );
		return check.Result();
	}

	static void Big( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, BlueprintTool tool, BlueprintTestUndoListener listener, List<string> numbers )
	{
		var scene = Game.ActiveScene;

		// The older entry: a small paste of two linked props.
		var a = world.Prop( new Vector3( 0f, -400f, 0f ), "undo_slice_small" );
		var b = world.Prop( new Vector3( 60f, -400f, 0f ), "undo_slice_small" );
		world.Link( a, b );
		check.Equal( null, world.Copy( a ), "the small pair copies" );
		tool.RequestPaste( default, 0f, true, true, true );
		var small = BlueprintCallers.For( world.Caller ).Job;
		check.True( small is not null, "the small paste is queued" );
		if ( small is null ) return;
		small.RunToEnd();
		world.Track( small.Roots );

		// The big one: 200 props in a block.
		for ( var i = 0; i < Count; i++ ) world.Prop( new Vector3( (i % 20) * 40f, (i / 20) * 40f, 0f ), "undo_slice_prop" );
		check.Equal( null, world.CopyArea( new Vector3( 19 * 20f, 9 * 20f, 0f ), 20 * 40f + 100f, false ), "the block copies" );
		check.Equal( Count, world.LastCount, "with every prop" );

		BlueprintCallers.For( world.Caller ).Job = null;
		tool.RequestPaste( default, 0f, true, true, true );
		var big = BlueprintCallers.For( world.Caller ).Job;
		check.True( big is not null && big != small, "the big paste is queued" );
		if ( big is null || big == small ) return;
		big.RunToEnd();
		world.Track( big.Roots );
		check.True( big.IsDone && !big.IsCancelled && big.Roots.Count == Count, "the big paste is in" );

		// The Removal lane at its defaults, on the real clock.
		policy.RemovalMsPerTick = 0.5;
		var driver = BlueprintPasteDriver.For( scene );
		driver.StepRemoval( false );
		var undone = listener.Undone;

		var watch = System.Diagnostics.Stopwatch.StartNew();
		Player.RunUndo( world.Caller );
		var undoMs = watch.Elapsed.TotalMilliseconds;
		numbers.Add( $"undo_{Count}_ms={undoMs:0.###}" );

		// Warm bound (measured about 4.6 to 4.8 ms: Sandbox's undo, the hand-over of 200 roots and one
		// Removal burst). A regression back to destroying everything in the undo frame would pass it.
		check.True( undoMs < 12.0, $"the undo call itself stays cheap ({undoMs:0.##} ms)" );

		check.Equal( undone + 1, listener.Undone, "one undo ran" );
		check.Equal( "#blueprint.undo.paste", listener.LastName, "the paste's entry" );
		check.Equal( 1, listener.LastCount, "holding one object: its bundle" );

		var left = big.Roots.Where( x => x.IsValid() && !x.IsDestroyed ).ToList();
		var burst = Count - left.Count;
		check.True( burst <= policy.RemoveObjectsPerTick, $"the undo's own burst removes at most a step's objects ({burst})" );
		check.True( left.Count > 0, "most roots wait for later steps" );
		check.True( left.All( x => (x.Flags & GameObjectFlags.NotSaved) != 0 ), "every waiting root is NotSaved at once" );
		check.True( left.All( x => !x.Enabled && !x.Active ), "and inert: the queue makes each root NotSaved and disabled" );
		check.True( left.All( x => x.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ).All( r => !r.Active ) ), "with every body inactive under it" );
		check.True( left.All( x => BlueprintRemoval.IsPending( x ) ), "and pending removal" );
		check.True( small.Roots.All( x => x.IsValid() && !x.IsDestroyed ), "the older paste is untouched" );

		// The next undo reaches the older entry at once, before the big one is gone.
		var pair = small.Roots.ToList();
		Player.RunUndo( world.Caller );
		check.Equal( undone + 2, listener.Undone, "the next undo ran" );
		check.Equal( 2, pair.Count, "the older entry still identifies both linked roots" );
		check.True( pair.All( x => x.IsValid() && !x.IsDestroyed && !x.Enabled && !x.Active &&
			(x.Flags & GameObjectFlags.NotSaved) != 0 && BlueprintRemoval.IsPending( x ) ),
			"the smaller undo goes inert immediately and waits behind the first undo" );
		check.True( left.Any( x => x.IsValid() && !x.IsDestroyed ), "while the big one is still being removed" );

		var steps = 0;
		var over = 0;
		var tooMany = 0;
		var spent = 0.0;
		var objects = 0;
		while ( BlueprintRemoval.Queue().PendingCount > 0 && steps++ < 200 )
		{
			var removed = driver.StepRemoval( false );
			objects += removed;
			spent += driver.Removal.Spent;
			if ( !driver.Removal.Within( 0.25 ) ) over++;
			if ( removed > policy.RemoveObjectsPerTick ) tooMany++;
		}

		var predicted = Math.Max( (left.Count + policy.RemoveObjectsPerTick - 1) / policy.RemoveObjectsPerTick, (int)Math.Ceiling( spent / policy.RemovalMsPerTick ) ) + 2;
		check.Equal( 0, over, "every step stays within its limit plus one root" );
		check.Equal( 0, tooMany, "no step removes more than RemoveObjectsPerTick objects" );
		check.True( left.All( x => !x.IsValid() || x.IsDestroyed ), "every root is gone" );
		check.True( pair.All( x => !x.IsValid() || x.IsDestroyed ), "both older roots are destroyed after draining" );
		check.Equal( 0, BlueprintRemoval.Queue().PendingCount, "neither undo left pending roots" );
		check.True( steps <= predicted, $"within the predicted steps: {steps} of {predicted}" );
		check.Equal( 0, BlueprintRemoval.Queue().OwnerCount, "the queue ends empty" );
		numbers.Add( $"removal_steps={steps} removal_ms_total={spent:0.###} objects={objects}" );

		// What the hand-over alone costs (NotSaved and disabled, per root), without Sandbox's undo or the burst.
		var spare = new List<GameObject>();
		for ( var i = 0; i < Count; i++ ) spare.Add( world.Prop( new Vector3( (i % 20) * 40f, (i / 20) * 40f, 400f ), "undo_slice_spare" ) );
		watch.Restart();
		BlueprintRemoval.Take( spare, world.Caller.Id, null, policy.RemoveObjectsPerTick );
		numbers.Add( $"take_{Count}_ms={watch.Elapsed.TotalMilliseconds:0.###}" );
		BlueprintRemoval.Flush();
	}

	static void MidPaste( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, BlueprintTool tool )
	{
		var scene = Game.ActiveScene;
		BlueprintPasteDriver.StopAll( scene );
		var corner = new Vector3( 0f, 600f, 0f );
		for ( var i = 0; i < 40; i++ ) world.Prop( corner + new Vector3( (i % 10) * 40f, (i / 10) * 40f, 0f ), "undo_mid_prop" );
		check.Equal( null, world.CopyArea( corner + new Vector3( 180f, 60f, 0f ), 500f, false ), "forty props copy" );
		check.Equal( 40, world.LastCount, "all forty" );

		BlueprintCallers.For( world.Caller ).Job = null;
		policy.PastePerTick = 4;
		tool.RequestPaste( default, 0f, true, true, true );
		var job = BlueprintCallers.For( world.Caller ).Job;
		check.True( job is not null, "the paste is queued" );
		if ( job is null ) return;

		var driver = BlueprintPasteDriver.Find( scene );
		var guard = 0;
		while ( job.Spawned < 8 && !job.IsDone && guard++ < 50 )
		{
			driver.NewTick();
			driver.StepPastes();
		}

		world.Track( job.Roots );
		check.True( job.Bundle is not null, "the paste has its bundle" );
		var unreleased = job.Roots.Skip( job.Spawned ).ToList();
		check.True( unreleased.Count > 0, "some roots haven't come in yet" );

		Player.RunUndo( world.Caller );
		check.True( job.Bundle is { IsRemoved: true }, "the undo removed the bundle" );

		var enabled = 0;
		guard = 0;
		while ( !job.IsDone && guard++ < 50 )
		{
			driver.NewTick();
			driver.StepPastes();
			driver.StepRemoval( false );
			enabled += unreleased.Count( x => x.IsValid() && !x.IsDestroyed && x.Enabled );
		}

		check.Equal( 0, enabled, "no unreleased root is ever switched on" );
		check.True( job.IsDone && job.IsCancelled, "the paste ends cancelled" );
	}
}
