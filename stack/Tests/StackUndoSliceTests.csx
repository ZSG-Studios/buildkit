/// <summary>
/// Undoing a big stack doesn't remove every copy in one frame: the undo hands the copies to the removal
/// queue (NotSaved and frozen at once), removes a few inside the step's removal window, and every later
/// step removes at most the window plus one copy and at most 64 objects, newest copy first, until all
/// are gone within ceil(50 / per step) + 2 steps. The bundle, the owner ring and the pending set end
/// empty, and the next undo reaches the older entry at once. Time is driven through StackClock's override
/// (every clock read moves it on 0.04 ms, so each removed copy costs 0.04 ms); a real-clock run of 20
/// bundles of 50 undone at once is logged as the measurement.
/// </summary>
public static class StackUndoSliceTests
{
	const double PerRead = 0.04;

	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		StackRemoval.Clear();
		var me = Connection.Local;
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var policy = StackServerHost.Policy();
		var state = StackServerHost.State();
		var queue = StackRemoval.Queue();
		var holder = new GameObject( player.GameObject, true, "stack_test_tool" );
		var tool = holder.AddComponent<StackTool>( false );
		var prop = StackFixture.Prop();
		var placed = new List<GameObject>();
		var clock = new double[] { 1000.0 };

		try
		{
			// An older entry (a small stack) and a 50-copy chain-welded stack on top of it.
			policy.CopyMsPerTick = 0;
			policy.SpawnsPerTick = 50;
			policy.SpawnsPerTickTotal = 0;
			var older = Stack( tool, me, prop, new StackRequest { Count = StackTool.DirectUndoMax, Freeze = true } );
			placed.AddRange( older );
			check.Equal( StackTool.DirectUndoMax, older.Count, "the older stack is placed" );
			var big = Stack( tool, me, prop, new StackRequest { Count = 50, Weld = StackWeld.Chain, NoCollide = true, Freeze = true } );
			placed.AddRange( big );
			check.Equal( 50, big.Count, "the big stack is placed" );
			if ( big.Count != 50 ) return check.Result();
			var bundle = Bundle( big[0] );
			check.True( bundle is not null && bundle.Members.Count == 50, "its bundle holds the 50 copies" );
			check.Equal( me.Id, bundle?.OwnerId ?? Guid.Empty, "and knows whose they are" );

			// The undo: a burst inside this step's removal window, the rest handed over.
			StackClock.State().Override = () => clock[0] += PerRead;
			StackServerHost.OpenRemoval( false );
			var perStep = (int)Math.Floor( policy.RemovalMsPerTick / PerRead ) + 1;
			var destroyedBefore = queue.Destroyed;
			Player.RunUndo( me );
			var burst = (int)( queue.Destroyed - destroyedBefore );
			check.True( burst >= 1 && burst <= policy.ImmediateRoots, $"the undo removed {burst} copies at once, at most {policy.ImmediateRoots}" );
			check.True( state.Removal.Within( 0 ), "within the removal window plus one copy" );
			check.True( big.All( x => !x.IsValid() || ( x.Flags & GameObjectFlags.NotSaved ) != 0 ), "every copy is NotSaved at once" );
			check.True( big.All( x => !x.IsValid() || x.IsDestroyed || Frozen( x ) ), "and frozen" );
			check.Equal( 50 - burst, queue.PendingCount, "the rest wait" );
			check.True( bundle is null || bundle.Members.Count == 0, "the bundle let go of its copies" );
			check.True( NewestFirst( big ), "the newest went first" );
			check.True( StackTool.Leaving( big[0] ) && StackServerHost.Check( me, big[0], StackFixture.Request( 1 ), 1000f )?.Reason == "stack.refuse.no_target", "a waiting copy isn't a target" );

			// Each step: the window plus one copy, at most 64 objects, newest first.
			var now = 2000f;
			var steps = 0;
			var bound = (int)Math.Ceiling( 50.0 / perStep ) + 2;
			while ( queue.PendingCount > 0 && steps < bound + 5 )
			{
				var roots = queue.Destroyed;
				var objects = queue.ObjectsDestroyed;
				StackServerHost.Tick( now += 0.02f );
				steps++;
				check.True( queue.Destroyed - roots <= perStep, $"step {steps}: {queue.Destroyed - roots} copies, at most {perStep}" );
				check.True( queue.ObjectsDestroyed - objects <= policy.RemoveObjectsPerTick, $"step {steps}: at most {policy.RemoveObjectsPerTick} objects" );
				check.True( state.Removal.Within( 0 ), $"step {steps}: within the removal window plus one copy" );
				check.True( NewestFirst( big ), $"step {steps}: newest first" );
			}
			check.True( steps <= bound, $"all gone in {steps} steps, within {bound}" );
			check.True( big.All( x => !x.IsValid() || x.IsDestroyed ), "every copy is gone" );
			check.Equal( 0, queue.PendingCount, "nothing pending" );
			check.Equal( 0, queue.OwnerCount, "no owner in the removal ring" );
			check.True( bundle is null || bundle.Members.Count == 0, "the bundle is empty" );

			// The next undo reaches the older stack at once.
			StackClock.State().Override = null;
			Player.RunUndo( me );
			check.True( older.All( x => !x.IsValid() || x.IsDestroyed ), "the next undo removes the older stack" );
			check.True( prop.IsValid() && !prop.IsDestroyed, "the original stays" );

			// A catch-up step removes nothing.
			var queued = Loose( placed, 12 );
			var skipped = new StackTickBudget { Name = "skip" };
			skipped.Begin( 1, true );
			StackRemoval.Take( queued, Guid.NewGuid(), skipped, 64 );
			StackServerHost.Tick( now += 0.02f, true );
			check.Equal( 12, queue.PendingCount, "a catch-up step removes nothing" );
			StackServerHost.Tick( now += 0.02f );
			check.True( queue.PendingCount < 12, "the next step does" );
			StackRemoval.Flush();

			Measure( check, placed, now );
			Threshold( check, placed );
		}
		finally
		{
			StackClock.State().Override = null;
			StackFixture.ResetHost();
			StackRemoval.Clear();
			StackFixture.Destroy( placed );
			StackFixture.Destroy( prop );
			holder.DestroyImmediate();
		}

		return check.Result();
	}

	static void Threshold( StackCheck check, List<GameObject> placed )
	{
		var queue = StackRemoval.Queue();
		check.Equal( 8, StackServerHost.Policy().ImmediateRoots, "default immediate threshold" );
		foreach ( var live in new[] { 8, 9, 12 } )
		{
			var bundle = StackUndoBundle.Create( Game.ActiveScene );
			placed.Add( bundle.GameObject );
			bundle.OwnerId = Guid.NewGuid();
			var copies = Loose( placed, live + 1 );
			foreach ( var copy in copies ) bundle.Add( copy );
			// The bundle retains a dead entry before the threshold and live roots beyond it.
			copies[0].DestroyImmediate();
			copies.RemoveAt( 0 );
			check.Equal( live + 1, bundle.Members.Count, "dead member remains in the bundle" );

			// Suppress the burst so every handed-over root can be checked by identity.
			StackServerHost.OpenRemoval( true );
			var before = queue.Taken;
			check.True( StackServerHost.Removed( bundle ), $"handled {live} live roots" );
			check.Equal( 0, bundle.Members.Count, "bundle released every reference" );
			var queued = live > 8 ? live : 0;
			check.Equal( (long)queued, queue.Taken - before, $"handover count for {live} live roots" );
			check.Equal( queued, queue.PendingCount, "only live roots are pending" );
			if ( live == 8 )
				check.True( copies.All( x => !x.IsValid() || x.IsDestroyed ), "eight live roots removed immediately" );
			else
				check.True( copies.All( x => StackRemoval.IsPending( x ) && !x.Enabled ), "entire live list queued and inert, including the tail" );
			check.Equal( queued, StackRemoval.Flush(), "all queued roots cleaned up" );
		}
	}

	// Real clock, default policy: 20 bundles of 50 undone in one call, then stepped until empty.
	static void Measure( StackCheck check, List<GameObject> placed, float now )
	{
		var policy = StackServerHost.Policy();
		policy.Reset();
		var queue = StackRemoval.Queue();
		var holders = new List<GameObject>();
		for ( var b = 0; b < 20; b++ )
		{
			var bundle = StackUndoBundle.Create( Game.ActiveScene );
			bundle.OwnerId = Guid.NewGuid();
			holders.Add( bundle.GameObject );
			placed.Add( bundle.GameObject );
			foreach ( var copy in Loose( placed, 50 ) ) bundle.Add( copy );
		}

		StackServerHost.OpenRemoval( false );
		var burstFrom = queue.ObjectsDestroyed;
		var watch = System.Diagnostics.Stopwatch.StartNew();
		var found = StackUndoBundle.Undone( new UndoEvent { Objects = holders } );
		watch.Stop();
		var undoMs = watch.Elapsed.TotalMilliseconds;
		check.Equal( 20, found, "the undo found the 20 bundles" );
		var burstObjects = queue.ObjectsDestroyed - burstFrom;
		check.True( burstObjects <= policy.RemoveObjectsPerTick + 1, $"20 undos in one step burst {burstObjects} objects together, within the step's cap of {policy.RemoveObjectsPerTick} plus one copy" );

		var worst = 0.0;
		var worstObjects = 0L;
		var steps = 0;
		while ( queue.PendingCount > 0 && steps < 2000 )
		{
			var objects = queue.ObjectsDestroyed;
			var step = System.Diagnostics.Stopwatch.StartNew();
			StackServerHost.Tick( now += 0.02f );
			step.Stop();
			steps++;
			worst = Math.Max( worst, step.Elapsed.TotalMilliseconds );
			worstObjects = Math.Max( worstObjects, queue.ObjectsDestroyed - objects );
		}
		check.Equal( 0, queue.PendingCount, "the 1000 copies are all removed" );
		check.True( worstObjects <= policy.RemoveObjectsPerTick, $"no step removed more than {policy.RemoveObjectsPerTick} objects ({worstObjects})" );
		Log.Info( $"Stack measure: undo of 20 bundles x 50 copies: undo call {undoMs:0.00} ms ({burstObjects} objects at once), then {steps} steps, worst step {worst:0.00} ms, at most {worstObjects} objects a step" );
	}

	// Places a stack through the tool and runs it to the end. Returns its copies.
	static List<GameObject> Stack( StackTool tool, Connection me, GameObject prop, StackRequest request )
	{
		var copies = new List<GameObject>();
		if ( tool.Act( me, prop, request ) is not null ) return copies;

		var job = StackServerHost.State().For( me ).Active;
		if ( job is null ) return copies;
		for ( var i = 0; i < 100 && !job.Done; i++ ) StackServerHost.Tick( 1000f + i * 0.02f );
		copies.AddRange( job.Copies() );
		return copies;
	}

	static StackUndoBundle Bundle( GameObject copy )
	{
		foreach ( var bundle in Game.ActiveScene.GetAll<StackUndoBundle>() )
			if ( bundle.Members.Contains( copy ) ) return bundle;

		return null;
	}

	// Plain frozen props (not networked), added to placed for cleanup.
	static List<GameObject> Loose( List<GameObject> placed, int count )
	{
		var list = new List<GameObject>();
		for ( var i = 0; i < count; i++ )
		{
			var go = StackFixture.Prop( StackFixture.Origin + new Vector3( 600, i * 40, 0 ), Rotation.Identity );
			list.Add( go );
			placed.Add( go );
		}

		return list;
	}

	// Removed copies are always the newest: once one is still there, every older one is too.
	static bool NewestFirst( List<GameObject> copies )
	{
		var seenAlive = false;
		for ( var i = copies.Count - 1; i >= 0; i-- )
		{
			var gone = !copies[i].IsValid() || copies[i].IsDestroyed;
			if ( !gone ) seenAlive = true;
			else if ( seenAlive ) return false;
		}

		return true;
	}

	static bool Frozen( GameObject go )
	{
		foreach ( var body in go.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
			if ( body.MotionEnabled ) return false;

		return true;
	}
}
