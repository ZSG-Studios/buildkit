/// <summary>
/// The host's bounds for many players: work is shared round-robin across owners, detaching costs
/// a component's own wires, per-owner counts are kept (and match a full scan), wire and server
/// component caps, the sliced sweep, thinkers and emitters as their own sets, readouts per
/// watcher, the shared physics query budget, sensor and screen rates, the camera pose thresholds,
/// button presses and the server-wide sound window.
/// </summary>
public static class CircuitScaleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		try
		{
			CircuitLimits.Reset();
			Policy( check );
			OwnerFairness( check, rig );
			Detaching( check, rig );
			Counts( check, rig );
			Caps( check, rig );
			Sweep( check, rig );
			Sets( check, rig );
			Readouts( check, rig );
			Physics( check, rig );
			Sensors( check, rig );
			Camera( check, rig );
			Press( check, rig );
			Sounds( check, rig );
		}
		finally
		{
			policy.Reset();
			CircuitLimits.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	// Every new budget is in the policy objects, and Reset puts it back.
	static void Policy( CircuitCheck check )
	{
		var settings = new CircuitPolicySettings();
		var defaults = new CircuitPolicySettings();
		settings.MaxWorkPerOwnerPerTick = 1;
		settings.MaxReadoutChars = 2;
		settings.ReadoutWatchesPerSecond = 3;
		settings.PruneComponentsPerTick = 4;
		settings.MaxComponentsTotal = 5;
		settings.MaxWiresPerPlayer = 6;
		settings.GroupChecksPerTick = 7;
		settings.MaxWireUndosPerPlayer = 9;
		var caps = settings.Components;
		caps.FinderMaxRange = 10;
		caps.RangerTracesPerSecond = 11;
		caps.SocketScansPerSecond = 12;
		caps.PhysicsQueriesPerTick = 13;
		caps.PhysicsQueriesPerOwnerPerTick = 14;
		caps.SoundsPerSecondTotal = 15;
		caps.ScreenUpdatesPerSecond = 16;
		caps.DisplayCharsPerPlayerPerSecond = 17;
		caps.MaxPressDistance = 18;
		caps.PressesPerSecond = 19;
		settings.GroupByJoints = false;
		settings.Reset();
		var fresh = defaults.Components;
		check.True( settings.MaxWorkPerOwnerPerTick == defaults.MaxWorkPerOwnerPerTick && settings.MaxReadoutChars == defaults.MaxReadoutChars
			&& settings.ReadoutWatchesPerSecond == defaults.ReadoutWatchesPerSecond && settings.PruneComponentsPerTick == defaults.PruneComponentsPerTick
			&& settings.MaxComponentsTotal == defaults.MaxComponentsTotal && settings.MaxWiresPerPlayer == defaults.MaxWiresPerPlayer
			&& settings.GroupChecksPerTick == defaults.GroupChecksPerTick
			&& settings.MaxWireUndosPerPlayer == defaults.MaxWireUndosPerPlayer && settings.GroupByJoints == defaults.GroupByJoints, "Reset puts the host budgets back" );
		check.True( caps.FinderMaxRange == fresh.FinderMaxRange && caps.RangerTracesPerSecond == fresh.RangerTracesPerSecond
			&& caps.SocketScansPerSecond == fresh.SocketScansPerSecond && caps.PhysicsQueriesPerTick == fresh.PhysicsQueriesPerTick
			&& caps.PhysicsQueriesPerOwnerPerTick == fresh.PhysicsQueriesPerOwnerPerTick && caps.SoundsPerSecondTotal == fresh.SoundsPerSecondTotal
			&& caps.ScreenUpdatesPerSecond == fresh.ScreenUpdatesPerSecond && caps.DisplayCharsPerPlayerPerSecond == fresh.DisplayCharsPerPlayerPerSecond
			&& caps.MaxPressDistance == fresh.MaxPressDistance && caps.PressesPerSecond == fresh.PressesPerSecond, "and the component budgets" );

		var chip = new CircuitChipPolicy();
		var chipDefaults = new CircuitChipPolicy();
		chip.OwnerTimePerTickMs = 1;
		chip.ServerTimePerTickMs = 2;
		chip.ChatRunsPerSpeakerPerSecond = 3;
		chip.CompileCacheEntries = 4;
		chip.MaxHologramsTotal = 5;
		chip.HologramModelLoadsServerPerTick = 6;
		chip.Reset();
		check.True( chip.OwnerTimePerTickMs == chipDefaults.OwnerTimePerTickMs && chip.ServerTimePerTickMs == chipDefaults.ServerTimePerTickMs
			&& chip.ChatRunsPerSpeakerPerSecond == chipDefaults.ChatRunsPerSpeakerPerSecond && chip.CompileCacheEntries == chipDefaults.CompileCacheEntries
			&& chip.MaxHologramsTotal == chipDefaults.MaxHologramsTotal && chip.HologramModelLoadsServerPerTick == chipDefaults.HologramModelLoadsServerPerTick, "and the chip budgets" );
	}

	// A component owned by the local player (owned before it attaches, as the spawn tool does).
	static CircuitComponent Owned( CircuitTestRig rig, string id, Vector3 position = default )
	{
		var go = new GameObject( false, "circuit_test_" + id );
		go.WorldPosition = position;
		rig.Keep( go );
		Ownable.Set( go, Connection.Local );
		var component = CircuitCatalog.Find( id ).Create( go );
		component.CatalogId = id;
		go.Enabled = true;
		return component;
	}

	// One owner's busy components can't hold everyone else's back: each owner gets
	// MaxWorkPerOwnerPerTick, and the queue serves owners in turn.
	static void OwnerFairness( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var local = Connection.Local.Id;

		var busy = new List<CircuitComponent>();
		for ( var i = 0; i < 6; i++ ) busy.Add( Owned( rig, "gate.negate", new Vector3( i * 20, 300, 0 ) ) );
		var free = rig.Spawn( "gate.negate", new Vector3( 0, 340, 0 ) );

		// The whole tick's budget is 2: queued after six of the local player's, the unowned one still runs.
		CircuitSystem.Step( 0 );
		policy.MaxWorkPerTick = 2;
		for ( var i = 0; i < busy.Count; i++ )
		{
			if ( busy[i].Accept( "A", CircuitValue.Of( 10.0 + i ) ) ) CircuitSystem.MarkDirty( busy[i] );
		}

		if ( free.Accept( "A", CircuitValue.Of( 7.0 ) ) ) CircuitSystem.MarkDirty( free );
		CircuitSystem.Flush();
		check.Equal( -7.0, CircuitTestRig.Number( free ), "an owner queued last still gets a turn when the budget runs short" );
		check.Equal( 1, busy.Count( x => CircuitTestRig.Number( x ) < 0 ), "the busy owner got one turn of the two" );
		check.Equal( 5, busy.Count( x => state.Queued.Contains( x ) ), "the rest stay queued for the next tick" );
		policy.MaxWorkPerTick = new CircuitPolicySettings().MaxWorkPerTick;
		CircuitSystem.Step( 0 );
		check.Equal( 6, busy.Count( x => CircuitTestRig.Number( x ) < 0 ), "and run next tick" );

		// Per owner: a self-feeding loop per component would take MaxEvaluationsPerTick each.
		policy.MaxWorkPerOwnerPerTick = 3;
		var loops = new List<CircuitComponent>();
		for ( var i = 0; i < 4; i++ )
		{
			var not = Owned( rig, "gate.not", new Vector3( i * 20, 380, 0 ) );
			rig.Wire( not, "Out", not, "A" );
			loops.Add( not );
		}

		CircuitSystem.Step( 0 );
		state.WorkByOwner.TryGetValue( local, out var spent );
		check.True( spent <= 3, $"one owner's components do at most MaxWorkPerOwnerPerTick a tick ({spent})" );
		rig.Feed( free, "A", 8.0 );
		check.Equal( -8.0, CircuitTestRig.Number( free ), "another owner's component runs in the same tick" );
		state.WorkByOwner.TryGetValue( local, out spent );
		check.True( spent <= 3, $"still at most 3 ({spent})" );

		foreach ( var not in loops ) not.GameObject.Enabled = false;
		policy.MaxWorkPerOwnerPerTick = new CircuitPolicySettings().MaxWorkPerOwnerPerTick;
		CircuitSystem.Step( 0 );
	}

	// Detaching costs the component's own wires: no walk of every source's listeners, and no
	// stale entries left behind.
	static void Detaching( CircuitCheck check, CircuitTestRig rig )
	{
		var state = CircuitSystem.State();
		var source = Owned( rig, "gate.negate", new Vector3( 0, 420, 0 ) );
		var targets = new List<CircuitComponent>();
		for ( var i = 0; i < 3; i++ )
		{
			var target = Owned( rig, "gate.abs", new Vector3( i * 20, 440, 0 ) );
			rig.Wire( source, "Out", target, "A" );
			targets.Add( target );
		}

		check.Equal( 3, state.Listeners[source].Count, "the source has three listeners" );
		check.True( state.Sources[targets[0]].Contains( source ), "each target knows its source" );

		targets[0].GameObject.Enabled = false;
		check.True( !state.Listeners[source].Contains( targets[0] ), "a detached target leaves its source's listeners" );
		check.True( !state.Sources.ContainsKey( targets[0] ), "and its own sources entry goes" );

		targets[0].GameObject.Enabled = true;
		rig.Feed( source, "A", 3.0 );
		check.Equal( 3.0, CircuitTestRig.Number( targets[0] ), "coming back, it listens again" );

		source.GameObject.Enabled = false;
		check.True( state.Listeners.ContainsKey( source ), "a disabled source keeps its listeners (it may come back)" );
		source.GameObject.Enabled = true;
		rig.Feed( source, "A", 4.0 );
		check.Equal( 4.0, CircuitTestRig.Number( targets[1] ), "and still delivers when it does" );

		source.GameObject.Destroy();
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
		check.True( !state.Listeners.ContainsKey( source ), "a destroyed source's listeners go within a tick or two" );
		check.True( targets.All( x => !state.Sources.TryGetValue( x, out var s ) || !s.Contains( source ) ), "no target is left listening to it" );

		// A source that was never enabled never detaches, so nothing but the tick can forget it.
		var asleep = new GameObject( false, "circuit_test_never_enabled" );
		rig.Keep( asleep );
		var never = asleep.AddComponent<CircuitConnectProbe>();
		CircuitSystem.Listen( never, targets[1] );
		CircuitSystem.Step( 0 );
		check.True( state.Listeners.ContainsKey( never ), "a source that isn't enabled yet keeps its listeners" );
		asleep.DestroyImmediate();
		CircuitSystem.Step( 0 );
		check.True( !state.Listeners.ContainsKey( never ), "destroyed without ever being enabled, it is forgotten" );
		check.True( !state.Sources.TryGetValue( targets[1], out var heard ) || !heard.Contains( never ), "and its target doesn't listen to it" );

		// Timing: detaching components with no wires among many wired sources.
		var many = new List<CircuitComponent>();
		for ( var i = 0; i < 200; i++ ) many.Add( rig.Spawn( "gate.add", new Vector3( i * 4, 460, 0 ) ) );
		var watch = System.Diagnostics.Stopwatch.StartNew();
		foreach ( var component in many ) component.GameObject.Enabled = false;
		var ms = watch.Elapsed.TotalMilliseconds;
		check.True( ms < 200, $"detaching 200 components took {ms:0.00} ms" );
		check.True( many.All( x => !state.Entries.ContainsKey( x ) && !state.Live.Contains( x ) ), "every one is forgotten" );
	}

	// Owned components and wires are counted per owner as they come and go, and the counts match a full scan.
	static void Counts( CircuitCheck check, CircuitTestRig rig )
	{
		var state = CircuitSystem.State();
		var local = Connection.Local;
		var a = Owned( rig, "gate.add", new Vector3( 0, 500, 0 ) );
		var b = Owned( rig, "gate.add", new Vector3( 20, 500, 0 ) );
		rig.Wire( a, "Out", b, "A" );
		rig.Wire( a, "Out", b, "B" );

		var scanned = state.Live.Count( x => x.IsValid() && x.Owner?.Id == local.Id );
		check.Equal( scanned, CircuitLimits.Owned( local ), "the owned count matches a scan of live components" );
		var wires = state.Live.Where( x => x.IsValid() && x.Owner?.Id == local.Id ).Sum( x => x.Wires.Count( w => w is not null ) );
		check.Equal( wires, CircuitLimits.Wires( local ), "the wire count matches a scan" );

		var before = CircuitLimits.Owned( local );
		b.GameObject.Enabled = false;
		check.Equal( before - 1, CircuitLimits.Owned( local ), "a detached component stops counting" );
		check.Equal( wires - 2, CircuitLimits.Wires( local ), "and so do its wires" );
		b.GameObject.Enabled = true;
		check.Equal( wires, CircuitLimits.Wires( local ), "and count again when it comes back" );

		// Ownership given after it attached is picked up.
		var late = rig.Spawn( "gate.add", new Vector3( 40, 500, 0 ) );
		var owned = CircuitLimits.Owned( local );
		Ownable.Set( late.GameObject, local );
		check.Equal( owned + 1, CircuitLimits.Owned( local ), "a component owned after it attached counts for its owner" );
	}

	// Wires through the host's Link hook as the local player, as the wire tool does. A wire is
	// data: there is no link pair to turn on.
	static string Link( CircuitComponent source, string output, CircuitComponent target, string input )
	{
		var result = CircuitLimits.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = source, Output = output, Target = target, Input = input } );
		return result.Reason;
	}

	// MaxWiresPerPlayer and MaxComponentsTotal.
	static void Caps( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var local = Connection.Local;
		var a = Owned( rig, "gate.add", new Vector3( 0, 540, 0 ) );
		var b = Owned( rig, "gate.add", new Vector3( 20, 540, 0 ) );
		CircuitLimits.Reset();

		policy.MaxWiresPerPlayer = CircuitLimits.Wires( local ) + 1;
		check.Equal( null, Link( a, "Out", b, "A" ), "a wire under the player's wire cap is made" );
		check.Equal( "circuit.refuse.wire_limit", Link( a, "Out", b, "B" ), "one more is refused" );
		check.Equal( null, Link( a, "Out", b, "A" ), "replacing a wire isn't a new one" );
		policy.MaxWiresPerPlayer = new CircuitPolicySettings().MaxWiresPerPlayer;

		policy.MaxComponentsTotal = CircuitSystem.State().Live.Count;
		check.True( CircuitLimits.CheckSpawn( local ) is not null, "at the server's component cap nobody may spawn" );
		policy.MaxComponentsTotal = 0;
		check.Equal( null, CircuitLimits.CheckSpawn( local ), "off, they may" );
		CircuitLimits.Reset();
	}

	// The tick checks a slice of components for dead wires, not all of them.
	static void Sweep( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		policy.PruneComponentsPerTick = 5;
		var total = state.Order.Count;
		var cursor = state.SweepCursor;
		CircuitSystem.Step( 0 );
		check.Equal( (cursor + Math.Min( 5, total )) % Math.Max( 1, state.Order.Count ), state.SweepCursor, "one tick sweeps PruneComponentsPerTick components" );

		// A wire from a destroyed source is dropped once the sweep reaches it.
		var a = Owned( rig, "gate.negate", new Vector3( 0, 580, 0 ) );
		var b = Owned( rig, "gate.abs", new Vector3( 20, 580, 0 ) );
		rig.Wire( a, "Out", b, "A" );
		rig.Feed( a, "A", 2.0 );
		a.GameObject.DestroyImmediate();
		for ( var i = 0; i <= state.Order.Count / 5 + 1; i++ ) CircuitSystem.Step( 0 );
		check.True( b.Wires.Count( x => x is not null ) == 0, "the dead wire is swept" );
		check.Equal( 0.0, CircuitTestRig.Number( b ), "and its input resets" );
		policy.PruneComponentsPerTick = new CircuitPolicySettings().PruneComponentsPerTick;
	}

	// Only thinking components think and only native-output components re-emit, each from their own set.
	static void Sets( CircuitCheck check, CircuitTestRig rig )
	{
		var state = CircuitSystem.State();
		var gate = rig.Spawn( "gate.add", new Vector3( 0, 620, 0 ) );
		var gps = rig.Spawn( "sensor.gps", new Vector3( 20, 620, 0 ) );
		check.True( !state.Thinkers.Contains( gate ), "a gate isn't a thinker" );
		check.True( state.Thinkers.Contains( gps ), "a sensor is" );
		check.True( state.Thinkers.Count < state.Live.Count, "the think pass skips components that don't think" );
		check.True( !state.Emitters.Contains( gate ), "a component whose native outputs nobody linked isn't re-sent every tick" );
		gps.GameObject.Enabled = false;
		check.True( !state.Thinkers.Contains( gps ), "a detached thinker leaves the set" );

		// Timing: idle ticks with many components that neither think nor change.
		var many = new List<CircuitComponent>();
		for ( var i = 0; i < 500; i++ ) many.Add( rig.Spawn( "gate.add", new Vector3( i * 4, 640, 0 ) ) );
		CircuitSystem.Step( 0 );
		var chips = CircuitChipSystem.State();
		var before = ChipCounts( chips );
		var recent = state.Recent.Count;
		var watch = System.Diagnostics.Stopwatch.StartNew();
		for ( var i = 0; i < 50; i++ ) CircuitSystem.Step( 0.02f );
		var perTick = watch.Elapsed.TotalMilliseconds / 50;
		var policy = CircuitPolicy.Current();
		policy.PruneComponentsPerTick = 0;
		watch = System.Diagnostics.Stopwatch.StartNew();
		for ( var i = 0; i < 50; i++ ) CircuitSystem.Step( 0.02f );
		var fullSweep = watch.Elapsed.TotalMilliseconds / 50;
		policy.PruneComponentsPerTick = new CircuitPolicySettings().PruneComponentsPerTick;
		// Read only when the check is about to fail, to say where the time went.
		var detail = perTick < 2 ? "" : Detail( state, chips, before, recent );
		check.True( perTick < 2, $"an idle tick with {state.Live.Count} live components took {perTick:0.000} ms ({fullSweep:0.000} ms sweeping all of them every tick){detail}" );
		foreach ( var component in many ) component.GameObject.Enabled = false;
	}

	static string ChipCounts( CircuitChipSystemState chips ) =>
		$"invalidations {chips.Invalidations}, compiles {chips.Compiles}, recovered {chips.Recovered}, stale {chips.Stale.Count}, loads {chips.Loads.Count}, failed {chips.Failed.Count}, machines {chips.Machines.Count}";

	static string Detail( CircuitSystemState state, CircuitChipSystemState chips, string before, int recent )
	{
		var lanes = $"last tick ms: gates {state.Gates.Spent:0.00}, removal {state.Removal.Spent:0.00}, grouping {state.Grouping.Spent:0.00}, chips {chips.Chips.Spent:0.00}, work {state.Work}";
		var sets = $"thinkers {state.Thinkers.Count}, emitters {state.Emitters.Count}, deferred {state.Deferred.Count}, departed {state.Departed.Count}, inert {state.Inert.Count}, grouping queue {state.GroupQueue.Count}, removed last tick {state.Removal.Items}";
		var after = ChipCounts( chips );
		var remaining = state.Recent.Count;

		// New unowned parts are rechecked for an owner every tick for RecentTicks. Time the tick again once that is over.
		for ( var i = 0; i <= CircuitSystem.RecentTicks + 16; i++ ) CircuitSystem.Step( 0.02f );
		var watch = System.Diagnostics.Stopwatch.StartNew();
		for ( var i = 0; i < 50; i++ ) CircuitSystem.Step( 0.02f );
		var settled = watch.Elapsed.TotalMilliseconds / 50;
		return $". Before the loops: {before}, rechecking {recent}. After: {after}, rechecking {remaining}. {lanes}; {sets}. With no parts left to recheck ({state.Recent.Count}): {settled:0.000} ms";
	}

	// Readouts go to watchers only, cut to MaxReadoutChars, and watching is rate limited.
	static void Readouts( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var a = rig.Spawn( "gate.add", new Vector3( 0, 680, 0 ) );
		var b = rig.Spawn( "gate.add", new Vector3( 20, 680, 0 ) );

		policy.MaxReadoutChars = 8;
		CircuitSystem.Watch( Connection.Local, a );
		rig.Feed( a, "A", 123456.0 );
		for ( var i = 0; i < policy.ReadoutEveryTicks; i++ ) CircuitSystem.Step( 0 );
		check.True( a.Readout is not null && a.Readout.Length <= 8 && a.Readout.EndsWith( "…" ), $"a readout is cut to MaxReadoutChars ({a.Readout})" );
		check.True( string.IsNullOrEmpty( b.Readout ), "an unwatched component gets none" );
		policy.MaxReadoutChars = new CircuitPolicySettings().MaxReadoutChars;
		CircuitLimits.Watch( Connection.Local, null );
		check.True( !state.Watches.ContainsKey( Connection.Local.Id ) && !state.Watched.ContainsKey( a ), "release removes the viewer and its target" );

		CircuitLimits.Reset();
		var changes = 0;
		var watching = (CircuitComponent)null;
		for ( var i = 0; i < 30; i++ )
		{
			CircuitLimits.Watch( Connection.Local, i % 2 == 0 ? a : b );
			var now = state.Watches.TryGetValue( Connection.Local.Id, out var watch ) ? watch.Target : null;
			if ( now is not null && now != watching ) changes++;
			watching = now;
		}

		check.Equal( policy.ReadoutWatchesPerSecond, changes, "a player changes what they watch at most ReadoutWatchesPerSecond a second" );
		check.True( !state.Watches.ContainsKey( Connection.Local.Id ) && !state.Watched.ContainsKey( a ) && !state.Watched.ContainsKey( b ),
			"a denied retarget leaves neither component watched" );
		CircuitLimits.Watch( Connection.Local, null );
		CircuitLimits.Watch( Connection.Local, a );
		check.True( !state.Watches.ContainsKey( Connection.Local.Id ) && !state.Watched.ContainsKey( a ), "release cannot reopen an exhausted window" );
		check.Equal( policy.ReadoutWatchesPerSecond, CircuitLimits.Watches().Count( Connection.Local.Id ), "release and denial preserve the full watch window" );
		CircuitLimits.Reset();
	}

	// Physics queries share a per-tick budget per owner and for the server.
	static void Physics( CircuitCheck check, CircuitTestRig rig )
	{
		var limits = CircuitHost.Limits();
		var state = CircuitSystem.State();
		var one = Guid.NewGuid();
		var two = Guid.NewGuid();
		limits.PhysicsQueriesPerOwnerPerTick = 2;
		limits.PhysicsQueriesPerTick = 3;
		CircuitSystem.Step( 0 );
		check.True( CircuitSystem.QueryFor( one ) && CircuitSystem.QueryFor( one ), "an owner gets PhysicsQueriesPerOwnerPerTick" );
		check.True( !CircuitSystem.QueryFor( one ), "and no more" );
		check.True( CircuitSystem.QueryFor( two ), "another owner gets theirs" );
		check.True( !CircuitSystem.QueryFor( two ) && !CircuitSystem.CanQueryFor( two ), "until the server's total is spent" );
		CircuitSystem.Step( 0 );
		check.True( CircuitSystem.CanQueryFor( one ), "the budget is per tick" );

		// Rangers share their owner's budget: five rangers, two traces.
		limits.RangerTracesPerSecond = 0;
		limits.PhysicsQueriesPerTick = 0;
		var rangers = new List<CircuitComponent>();
		for ( var i = 0; i < 5; i++ ) rangers.Add( Owned( rig, "sensor.ranger", new Vector3( i * 30, 720, 0 ) ) );
		CircuitSystem.Step( 0.02f );
		check.Equal( 2, state.Physics.Of( Connection.Local.Id ), "five rangers of one owner trace twice in a tick" );
		check.True( state.Physics.Refused >= 3, $"the others keep their last reading ({state.Physics.Refused} refused)" );
		foreach ( var ranger in rangers ) ranger.GameObject.Enabled = false;
		limits.Reset();
	}

	// Sensors look no more often than their rate, and the finder's reach is capped.
	static void Sensors( CircuitCheck check, CircuitTestRig rig )
	{
		var limits = CircuitHost.Limits();
		var ranger = (CircuitRanger)rig.Spawn( "sensor.ranger", new Vector3( 0, 760, 0 ) );
		var now = 10000.0;
		check.True( ranger.Due( now ), "a ranger traces" );
		check.True( !ranger.Due( now + 0.01 ), "not again within 1/RangerTracesPerSecond" );
		check.True( ranger.Due( now + 1.0 / limits.RangerTracesPerSecond + 0.001 ), "but after it" );

		var finder = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", new Vector3( 20, 760, 0 ) );
		finder.Range = 100000;
		check.True( finder.Reach <= limits.FinderMaxRange, $"a finder looks no further than FinderMaxRange ({finder.Reach})" );
		ranger.GameObject.Enabled = false;
		finder.GameObject.Enabled = false;
	}

	// Unchanged camera transforms should not trigger an owner update.
	static void Camera( CircuitCheck check, CircuitTestRig rig )
	{
		var camera = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 0, 800, 0 ) );
		var first = camera.View();
		rig.Run( 10, 0.02f );
		check.True( !CircuitFeedCamera.PoseChanged( first, camera.View() ), "stationary lens" );
		camera.WorldPosition += Vector3.Up * 50;
		check.True( CircuitFeedCamera.PoseChanged( first, camera.View() ), "moving lens" );
		camera.GameObject.Enabled = false;
	}

	// A press from a player comes only from nearby, at most PressesPerSecond a second.
	static void Press( CircuitCheck check, CircuitTestRig rig )
	{
		var limits = CircuitHost.Limits();
		var pawn = CircuitChipSystem.PlayerObject( Connection.Local );
		var near = pawn.IsValid() ? pawn.WorldPosition : Vector3.Zero;
		var button = (CircuitButton)rig.Spawn( "input.button", near );
		var far = (CircuitButton)rig.Spawn( "input.button", near + new Vector3( 5000, 0, 0 ) );
		CircuitLimits.Reset();

		if ( pawn.IsValid() )
		{
			check.True( CircuitLimits.CheckPress( button, Connection.Local, 100 ), "a player may press a button by them" );
			check.True( !CircuitLimits.CheckPress( far, Connection.Local, 100 ), "but not one across the map" );
		}

		CircuitLimits.Reset();
		limits.MaxPressDistance = 0;
		var allowed = 0;
		for ( var i = 0; i < 30; i++ )
		{
			if ( CircuitLimits.CheckPress( far, Connection.Local, 200 ) ) allowed++;
		}

		check.Equal( limits.PressesPerSecond, allowed, "presses are limited per player per second" );
		check.True( !CircuitLimits.CheckPress( far, null, 300 ), "a press from nobody is refused" );
		limits.Reset();
		CircuitLimits.Reset();
		button.GameObject.Enabled = false;
		far.GameObject.Enabled = false;
	}

	// Every sound on the server shares SoundsPerSecondTotal.
	static void Sounds( CircuitCheck check, CircuitTestRig rig )
	{
		var limits = CircuitHost.Limits();
		var emitter = rig.Spawn( "display.sound_emitter", new Vector3( 0, 840, 0 ) );
		CircuitLimits.Reset();
		limits.SoundsPerSecondTotal = 3;
		limits.SoundsPerPlayerPerSecond = 100;
		var played = 0;
		for ( var i = 0; i < 10; i++ )
		{
			if ( CircuitLimits.CheckSound( emitter, 500 ) ) played++;
		}

		check.Equal( 3, played, "the server plays at most SoundsPerSecondTotal a second" );

		CircuitLimits.Reset();
		limits.SoundsPerSecondTotal = 100;
		limits.SoundsPerPlayerPerSecond = 2;
		played = 0;
		for ( var i = 0; i < 10; i++ )
		{
			if ( CircuitLimits.CheckSound( emitter, 600 ) ) played++;
		}

		check.Equal( 2, played, "a refused owner sound doesn't use up the server's window" );
		check.Equal( 2, CircuitLimits.SoundsTotal().Count( CircuitLimits.Everyone ), "only played sounds count server-wide" );
		limits.Reset();
		CircuitLimits.Reset();
	}
}
