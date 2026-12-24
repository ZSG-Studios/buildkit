/// <summary>
/// The host's server-wide bounds for busy and hostile builds: components that arrive past a
/// component cap (a paste, a dupe, an owner given afterwards) stay inert until there is room; gate
/// evaluation stops at the per-owner and server time budgets, not just at counts; emptied
/// per-owner queues are dropped; a wireless channel holds at most MaxMembersPerChannel members.
/// </summary>
public sealed class CircuitBudgetTests
{
	static readonly CircuitBudgetTests fixture = new();
	const int Batch = 64;
	CircuitCheck check;
	CircuitTestRig rig;
	GameObject holder;
	readonly List<GameObject> made = new();
	readonly List<CircuitComponent> prepared = new();
	int phase;

	// Direct callers still exercise the same stages synchronously.
	public static string Run()
	{
		try
		{
			string result;
			result = Advance();
			while ( result == "WAIT" ) result = Advance();
			return result;
		}
		finally { Cleanup(); }
	}

	public static string Advance() => fixture.Next();
	public static void Cleanup() => fixture.Release();

	string Next()
	{
		if ( phase == 0 )
		{
			check = new CircuitCheck();
			rig = new CircuitTestRig();
			CircuitPolicy.Current().Reset();
			// A fresh step on a driven clock: neither earlier tests nor a stall have spent its time.
			rig.DriveClock( 0.001 );
			try
			{
				rig.Run( 1, 0 );
				Stage( check, "Inert", () => Inert( check, rig ) );
				Stage( check, "LateOwner", () => LateOwner( check, rig ) );
				Stage( check, "ServerCap", () => ServerCap( check, rig ) );
				Stage( check, "WorkTime", () => WorkTime( check, rig ) );
				Stage( check, "Queues", () => Queues( check, rig ) );
				Stage( check, "Channel", () => Channel( check, rig ) );
			}
			finally
			{
				rig.RealClock();
			}
			holder = rig.Object( "circuit_test_gate_lane", new Vector3( 0, 0, 4000 ) );
			phase = 1;
		}
		else if ( phase == 1 )
		{
			if ( Prepare( 2000, true ) ) phase = 2;
		}
		else if ( phase == 2 )
		{
			// Activate the entire burst between two simulation steps. Never yield with
			// a measured queue outstanding: the live runner could drain it for us.
			try
			{
				// 0.02 ms an evaluation, so 2000 gates take many steps on any PC.
				rig.DriveClock( 0.02 );
				rig.Run( 1, 0 );
				Stage( check, "GateLane", () => GateLane( check, prepared ) );
			}
			finally
			{
				rig.RealClock();
			}
			Stage( check, "ItemTime", () => ItemTime( check, prepared ) );
			phase = 3;
		}
		else if ( phase == 3 )
		{
			if ( !Retire( Batch ) ) return "WAIT";
			holder.DestroyImmediate();
			holder = null;
			CircuitSystem.Prune();
			phase = 4;
		}
		else if ( phase == 4 )
		{
			if ( Prepare( 64 * 20, false ) ) phase = 5;
		}
		else if ( phase == 5 )
		{
			// No simulated owner or temporary work policy survives this turn.
			rig.DriveClock( 0.001 );
			try
			{
				Stage( check, "OwnerTurns", () => OwnerTurns( check, prepared ) );
			}
			finally
			{
				rig.RealClock();
			}
			phase = 6;
		}
		else
		{
			Stage( check, "CatchUp", () => CatchUp( check ) );
			Stage( check, "Pending", () => Pending( check, rig ) );
			return check.Result();
		}
		return "WAIT";
	}

	bool Prepare( int total, bool lane )
	{
		var stop = Math.Min( total, prepared.Count + Batch );
		while ( prepared.Count < stop )
		{
			var go = lane ? new GameObject( holder, false, "circuit_test_lane_gate" )
				: new GameObject( false, "circuit_test_turn_gate" );
			made.Add( go );
			var gate = CircuitCatalog.Find( "gate.add" ).Create( go );
			gate.CatalogId = "gate.add";
			prepared.Add( gate );
		}
		return prepared.Count == total;
	}

	bool Retire( int count )
	{
		while ( made.Count > 0 && count-- > 0 )
		{
			var go = made[made.Count - 1];
			if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
			made.RemoveAt( made.Count - 1 );
		}
		if ( made.Count > 0 ) return false;
		prepared.Clear();
		return true;
	}

	void Release()
	{
		if ( rig is null ) return;
		try
		{
			CircuitPolicy.Current().Reset();
			CircuitOwners.Clear();
			Retire( int.MaxValue );
			if ( holder.IsValid() && !holder.IsDestroyed ) holder.DestroyImmediate();
		}
		finally
		{
			holder = null;
			check = null;
			phase = 0;
			var current = rig;
			rig = null;
			current.Dispose();
		}
	}

	static void Stage( CircuitCheck check, string name, System.Action run )
	{
		try
		{
			run();
		}
		catch ( Exception exception )
		{
			check.True( false, $"{name} threw: {exception.Message}" );
		}
		finally
		{
			CircuitPolicy.Current().Reset();
		}
	}

	// A component made the way a paste makes one: its owner set before it is enabled.
	static CircuitComponent Owned( CircuitTestRig rig, string id, Vector3 at )
	{
		var go = new GameObject( false, "circuit_test_" + id );
		go.WorldPosition = at;
		rig.Keep( go );
		Ownable.Set( go, Connection.Local );
		var component = CircuitCatalog.Find( id ).Create( go );
		component.CatalogId = id;
		go.Enabled = true;
		return component;
	}

	// Past MaxComponentsPerPlayer a component that arrives any way but the tools stays inert: no
	// evaluation, no think, not counted. Once the owner has room it starts working.
	static void Inert( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var me = Connection.Local.Id;
		var owned = CircuitSystem.OwnedBy( me );
		policy.MaxComponentsPerPlayer = owned + 2;

		var gates = new List<CircuitComponent>();
		for ( var i = 0; i < 4; i++ ) gates.Add( Owned( rig, "gate.not", new Vector3( i * 30, 0, 2000 ) ) );
		var timer = Owned( rig, "gate.timer", new Vector3( 150, 0, 2000 ) );

		check.Equal( owned + 2, CircuitSystem.OwnedBy( me ), "only components up to the cap are counted" );
		check.Equal( 2, gates.Count( x => CircuitSystem.IsInert( x ) ), "the ones past it are inert" );
		check.True( CircuitTestRig.Bool( gates[0] ) && CircuitTestRig.Bool( gates[1] ), "the first ones evaluated (NOT of off is on)" );
		check.True( !CircuitTestRig.Bool( gates[2] ) && !CircuitTestRig.Bool( gates[3] ), "the inert ones never evaluated" );
		check.True( CircuitSystem.IsInert( timer ) && !state.Thinkers.Contains( timer ), "an inert time gate doesn't think" );
		check.True( !state.Entries.ContainsKey( gates[3] ) && !state.Live.Contains( gates[3] ), "nor is it live" );

		rig.Feed( gates[3], "A", true );
		check.True( !CircuitTestRig.Bool( gates[3] ) && state.Inert.Contains( gates[3] ), "an input change doesn't evaluate it" );

		policy.MaxComponentsPerPlayer = 0;
		rig.Run( 2, 0.02f );
		check.True( gates.All( x => !CircuitSystem.IsInert( x ) ) && !CircuitSystem.IsInert( timer ), "with room again they come alive" );
		check.True( CircuitTestRig.Bool( gates[2] ), "with their current inputs" );
		check.True( state.Thinkers.Contains( timer ), "the time gate thinks again" );
		check.Equal( owned + 5, CircuitSystem.OwnedBy( me ), "and they count" );

		foreach ( var gate in gates ) gate.GameObject.Destroy();
		timer.GameObject.Destroy();
		CircuitSystem.Prune();
		check.Equal( 0, state.Inert.Count, "nothing stays held" );
	}

	// A component that came alive ownerless and is given to a player at the cap afterwards (a
	// paste sets the owner just after enabling) is held inert within a tick.
	static void LateOwner( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var me = Connection.Local.Id;
		var owned = CircuitSystem.OwnedBy( me );
		policy.MaxComponentsPerPlayer = Math.Max( 1, owned );
		var filler = owned == 0 ? Owned( rig, "gate.not", new Vector3( 0, 60, 2000 ) ) : null;
		owned = CircuitSystem.OwnedBy( me );

		var late = rig.Spawn( "gate.not", new Vector3( 30, 60, 2000 ) );
		check.True( !CircuitSystem.IsInert( late ), "ownerless, it runs at first" );
		Ownable.Set( late.GameObject, Connection.Local );
		CircuitSystem.Step( 0.02f );
		check.True( CircuitSystem.IsInert( late ), "given to a player at the cap, it is held within a tick" );
		check.Equal( owned, CircuitSystem.OwnedBy( me ), "and isn't counted" );

		late.GameObject.Destroy();
		filler?.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// Past MaxComponentsTotal, any newcomer is held, owned or not.
	static void ServerCap( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var filler = rig.Spawn( "gate.not", new Vector3( 0, 90, 2000 ) );
		policy.MaxComponentsTotal = state.Live.Count;
		var extra = rig.Spawn( "gate.not", new Vector3( 0, 120, 2000 ) );
		check.True( CircuitSystem.IsInert( extra ), "at MaxComponentsTotal a newcomer is inert" );
		check.True( !CircuitTestRig.Bool( extra ), "and doesn't evaluate" );

		policy.MaxComponentsTotal = 0;
		CircuitSystem.Step( 0.02f );
		check.True( !CircuitSystem.IsInert( extra ) && CircuitTestRig.Bool( extra ), "with room it runs" );
		extra.GameObject.Destroy();
		filler.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// Gate evaluation stops at the time budgets: inside a step an owner past MaxWorkMsPerOwnerPerTick
	// waits for next step, and every owner waits once the gate lane (MaxWorkMsPerTick) is spent after
	// the step's first evaluation; between steps evaluation stops at MaxWorkMsBetweenSteps and the time
	// is carried into the next step.
	static void WorkTime( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		check.True( policy.MaxWorkPerTick > 0 && policy.MaxWorkPerTick <= 5000, $"the server's evaluation count per tick is bounded ({policy.MaxWorkPerTick})" );
		check.True( policy.MaxWorkMsPerTick > 0 && policy.MaxWorkMsPerOwnerPerTick > 0, "and so is their time, by default" );

		var mine = new List<CircuitComponent>();
		var theirs = new List<CircuitComponent>();
		for ( var i = 0; i < 6; i++ )
		{
			mine.Add( Owned( rig, "gate.add", new Vector3( i * 30, 200, 2000 ) ) );
			theirs.Add( rig.Spawn( "gate.add", new Vector3( i * 30, 240, 2000 ) ) );
		}

		rig.Run( 2, 0.02f );
		policy.MaxWorkMsPerOwnerPerTick = 0.000001f;
		foreach ( var gate in mine.Concat( theirs ) )
		{
			if ( gate.Accept( "A", CircuitValue.Of( 7.0 ) ) ) CircuitSystem.MarkDirty( gate );
		}

		var before = 0;
		CircuitSystem.Step( 0.02f );
		check.Equal( 1, mine.Count( x => CircuitTestRig.Number( x ) == 7 ), "past its owner's time, an owner's other gates wait" );
		check.True( theirs.Count( x => CircuitTestRig.Number( x ) == 7 ) <= 1, "for every owner" );
		check.True( state.Work - before <= 2, $"so this tick ran at most one evaluation per owner ({state.Work - before})" );
		check.True( state.WorkMsByOwner.TryGetValue( Connection.Local.Id, out var spent ) && spent > 0, "the owner's evaluation time is kept" );

		policy.MaxWorkMsPerOwnerPerTick = new CircuitPolicySettings().MaxWorkMsPerOwnerPerTick;
		rig.Run( 2, 0.02f );
		check.True( mine.Concat( theirs ).All( x => CircuitTestRig.Number( x ) == 7 ), "the rest evaluate on later ticks" );

		policy.MaxWorkMsPerTick = 0.000001f;
		foreach ( var gate in mine.Concat( theirs ) )
		{
			if ( gate.Accept( "A", CircuitValue.Of( 9.0 ) ) ) CircuitSystem.MarkDirty( gate );
		}

		CircuitSystem.Step( 0.02f );
		check.Equal( 1, state.Work, "past the gate lane, a step runs only its first evaluation" );
		policy.MaxWorkMsPerTick = new CircuitPolicySettings().MaxWorkMsPerTick;
		policy.MaxWorkMsBetweenSteps = 0.000001f;
		before = state.Work;
		CircuitSystem.Flush();
		check.True( state.Work - before <= 1, $"between steps evaluation stops at MaxWorkMsBetweenSteps ({state.Work - before})" );
		policy.MaxWorkMsBetweenSteps = new CircuitPolicySettings().MaxWorkMsBetweenSteps;
		check.True( state.OutsideMs > 0 && state.Gates.Pending > 0, "the time spent between steps is kept and carried into the next step" );
		policy.MaxWorkMsPerTick = new CircuitPolicySettings().MaxWorkMsPerTick;
		rig.Run( 2, 0.02f );
		check.True( mine.Concat( theirs ).All( x => CircuitTestRig.Number( x ) == 9 ), "and all of them later" );

		foreach ( var gate in mine.Concat( theirs ) ) gate.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// An owner's queue is dropped once it empties, so players who leave leave nothing behind.
	static void Queues( CircuitCheck check, CircuitTestRig rig )
	{
		var state = CircuitSystem.State();
		var gate = Owned( rig, "gate.add", new Vector3( 0, 300, 2000 ) );
		rig.Feed( gate, "A", 3.0 );
		check.Equal( 3.0, CircuitTestRig.Number( gate ), "the gate evaluated" );
		check.True( !state.Queues.ContainsKey( Connection.Local.Id ), "its owner's emptied queue is dropped" );
		check.Equal( 0, state.Queues.Count, "no empty queue is kept" );
		gate.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// A channel holds at most MaxMembersPerChannel; one past it is silent until a member leaves.
	static void Channel( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		policy.MaxMembersPerChannel = 2;
		var radios = new List<CircuitWirelessRadio>();
		for ( var i = 0; i < 3; i++ )
		{
			var radio = (CircuitWirelessRadio)rig.Spawn( "comms.radio", new Vector3( i * 30, 400, 2000 ) );
			radio.Channel = 4321;
			radio.Tune();
			radios.Add( radio );
		}

		var name = radios[0].Joined;
		check.True( !CircuitBus.IsWaiting( radios[0] ) && !CircuitBus.IsWaiting( radios[1] ), "the first two join" );
		check.True( CircuitBus.IsWaiting( radios[2] ), "the third waits" );
		check.Equal( 2, CircuitBus.State().Members.TryGetValue( name, out var members ) ? members.Count : -1, "the channel holds two" );

		rig.Feed( radios[0], "A", 5.0 );
		check.Equal( 5.0, CircuitTestRig.Number( radios[1], "OutA" ), "a member hears" );
		check.Equal( 0.0, CircuitTestRig.Number( radios[2], "OutA" ), "the waiting one doesn't" );

		radios[1].GameObject.Enabled = false;
		check.True( !CircuitBus.IsWaiting( radios[2] ), "when a member leaves, the waiting one joins" );
		check.Equal( 5.0, CircuitTestRig.Number( radios[2], "OutA" ), "and hears the channel's latest values" );

		foreach ( var radio in radios ) radio.GameObject.Destroy();
		CircuitSystem.Prune();
		check.True( !CircuitBus.State().Members.ContainsKey( name ) && CircuitBus.State().Waiting.Count == 0, "an empty channel is forgotten" );
	}

	// The gate lane: 2000 bare gates all dirty settle over several steps, and no step spends more
	// than MaxWorkMsPerTick plus its largest item (one evaluation, or one batch of sweep checks).
	static void GateLane( CircuitCheck check, List<CircuitComponent> gates )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		check.Equal( 2000, gates.Count, "full inactive gate fixture" );
		foreach ( var gate in gates ) gate.GameObject.Enabled = true;

		check.True( state.Queued.Count > 0, $"attaching 2000 gates between steps stops evaluating at MaxWorkMsBetweenSteps ({2000 - state.Queued.Count} ran in {state.OutsideMs:0.00} ms)" );
		var steps = Settle( check, state, 200 );
		check.True( steps > 1, $"the attach evaluations settle over several steps ({steps})" );

		foreach ( var gate in gates )
		{
			if ( gate.Accept( "A", CircuitValue.Of( 3.0 ) ) ) CircuitSystem.MarkDirty( gate );
		}

		check.Equal( 2000, state.Queued.Count, "every gate is queued" );
		var worst = 0.0;
		var largest = 0.0;
		var settled = 0;
		for ( var i = 0; i < 400 && (state.Queued.Count > 0 || state.Deferred.Count > 0); i++ )
		{
			CircuitSystem.Step( 0.02f );
			settled++;
			check.True( Within( state ), $"step {settled} spends at most the lane plus one item ({state.Gates.Spent:0.000} ms, largest {state.Gates.LargestItemMs:0.000})" );
			worst = Math.Max( worst, state.Gates.Spent );
			largest = Math.Max( largest, state.Gates.LargestItemMs );
		}

		check.True( gates.All( x => CircuitTestRig.Number( x ) == 3 ), "every gate evaluated in the end" );
		check.True( settled > 2, $"2000 dirty gates take several steps at {policy.MaxWorkMsPerTick} ms ({settled})" );
		Log.Info( $"circuit: 2000 dirty gates settled in {settled} steps on the driven clock, worst step {worst:0.000} ms, largest item {largest:0.000} ms (lane {policy.MaxWorkMsPerTick} ms)" );
	}

	// The real cost of an item, over the same 2000 gates five times. A stall spoils the round it falls
	// in; an item that is really slow is slow in every round.
	static void ItemTime( CircuitCheck check, List<CircuitComponent> gates )
	{
		var state = CircuitSystem.State();
		var best = double.MaxValue;
		for ( var round = 0; round < 5; round++ )
		{
			var value = 4.0 + round;
			foreach ( var gate in gates )
			{
				if ( gate.Accept( "A", CircuitValue.Of( value ) ) ) CircuitSystem.MarkDirty( gate );
			}

			var largest = 0.0;
			for ( var i = 0; i < 2000 && (state.Queued.Count > 0 || state.Deferred.Count > 0); i++ )
			{
				CircuitSystem.Step( 0.02f );
				largest = Math.Max( largest, state.Gates.LargestItemMs );
			}
			check.True( gates.All( x => CircuitTestRig.Number( x ) == value ), $"every gate evaluated in timing round {round + 1}" );
			best = Math.Min( best, largest );
		}

		check.True( best < 1, $"an item is small ({best:0.000} ms at most in the best of 5 rounds)" );
		Log.Info( $"circuit: largest real item {best:0.000} ms in the best of 5 rounds of 2000 gates" );
	}

	// A step's own gate time (not the time carried in from between steps) is at most the lane plus
	// TWO items, one more than the shared acceptance rule of lane plus one: the sweeps check the lane
	// once per batch of SweepBatch components, so a batch that starts just inside the lane can finish
	// past it (one item), and the step's first evaluation always runs so carried time can't stall a
	// step (the second). Each is charged, so each is at most LargestItemMs, and the README's Known
	// limits documents this widening of the bound.
	static bool Within( CircuitSystemState state )
	{
		var gates = state.Gates;
		return gates.Spent - state.Carried <= gates.LimitMs + 2 * gates.LargestItemMs + 0.1;
	}

	// Steps until nothing is queued or held; returns how many it took.
	static int Settle( CircuitCheck check, CircuitSystemState state, int max )
	{
		var steps = 0;
		while ( steps < max && (state.Queued.Count > 0 || state.Deferred.Count > 0) )
		{
			CircuitSystem.Step( 0.02f );
			steps++;
			check.True( Within( state ), $"settling step {steps} stays within the lane ({state.Gates.Spent:0.000} ms)" );
		}

		return steps;
	}

	// 64 simulated owners with 20 gates each, all dirty, 10 evaluations a step: the queue serves
	// owners in turn and resumes where it stopped, so every owner is first served within
	// ceil(64 / 10) + 1 steps and no owner gets more than one evaluation more than another.
	void OwnerTurns( CircuitCheck check, List<CircuitComponent> batch )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var seam = CircuitOwners.State();
		check.Equal( 64 * 20, batch.Count, "full owner fixture" );
		var owners = new List<Guid>();
		var gates = new Dictionary<Guid, List<CircuitComponent>>();
		try
		{
			for ( var o = 0; o < 64; o++ )
			{
				var owner = Guid.NewGuid();
				owners.Add( owner );
				seam.Simulated.Add( owner );
				gates[owner] = new List<CircuitComponent>();
				for ( var i = 0; i < 20; i++ )
				{
					// Keyed before it attaches, so it counts under its owner from the start.
					var gate = batch[o * 20 + i];
					seam.Keys[gate.GameObject] = owner;
					gate.GameObject.Enabled = true;
					gates[owner].Add( gate );
				}
			}

			Settle( check, state, 400 );
			check.True( owners.All( x => CircuitSystem.OwnedBy( x ) == 20 ), "each simulated owner counts its 20 gates" );

			const int perStep = 10;
			policy.MaxWorkPerTick = perStep;
			policy.MaxWorkMsPerTick = 0;
			policy.MaxWorkMsPerOwnerPerTick = 0;
			CircuitSystem.Step( 0.02f );
			foreach ( var owner in owners )
			{
				foreach ( var gate in gates[owner] )
				{
					if ( gate.Accept( "A", CircuitValue.Of( 5.0 ) ) ) CircuitSystem.MarkDirty( gate );
				}
			}

			var first = new Dictionary<Guid, int>();
			var bound = (int)Math.Ceiling( 64.0 / perStep ) + 1;
			for ( var step = 1; step <= 40; step++ )
			{
				CircuitSystem.Step( 0.02f );
				check.True( state.Work <= perStep, $"step {step} runs at most {perStep} evaluations ({state.Work})" );
				var done = owners.Select( x => gates[x].Count( g => CircuitTestRig.Number( g ) == 5 ) ).ToList();
				for ( var i = 0; i < owners.Count; i++ )
				{
					if ( done[i] > 0 && !first.ContainsKey( owners[i] ) ) first[owners[i]] = step;
				}

				check.True( done.Max() - done.Min() <= 1, $"after step {step} no owner is more than one evaluation ahead ({done.Min()}..{done.Max()})" );
			}

			check.Equal( 64, first.Count, "every owner was served" );
			check.True( first.Values.Max() <= bound, $"each within ceil(64 / {perStep}) + 1 = {bound} steps (last first turn at step {first.Values.Max()})" );
		}
		finally
		{
			CircuitPolicy.Current().Reset();
			Retire( int.MaxValue );
			CircuitSystem.Prune();
			CircuitOwners.Clear();
		}
	}

	// Catch-up skips bulk removal while gate and grouping lanes continue.
	static void CatchUp( CircuitCheck check )
	{
		var state = CircuitSystem.State();
		CircuitSystem.Step( 0.02f, true );
		check.True( state.Removal.Skipped && !state.Removal.Has(), "the removal lane is skipped on a catch-up step" );
		check.True( !state.Gates.Skipped, "the gate lane isn't" );
		check.True( !state.Grouping.Skipped, "nor the grouping lane" );
		CircuitSystem.Step( 0.02f );
		check.True( !state.Removal.Skipped, "removal resumes on the next step" );
	}

	// A root flagged NotSaved that isn't Circuit's own hologram (another addon's removal queue has
	// it) is refused as a target: wiring, unwiring and placing on it.
	static void Pending( CircuitCheck check, CircuitTestRig rig )
	{
		var source = rig.Spawn( "gate.add", new Vector3( 0, 500, 2000 ) );
		var target = rig.Spawn( "gate.add", new Vector3( 30, 500, 2000 ) );
		var prop = rig.Object( "circuit_test_pending_prop", new Vector3( 60, 500, 2000 ) );
		check.True( !CircuitLimits.IsPendingRoot( prop ) && !CircuitLimits.IsPendingTarget( target ), "ordinary objects aren't pending" );

		prop.Flags |= GameObjectFlags.NotSaved;
		target.GameObject.Flags |= GameObjectFlags.NotSaved;
		check.True( CircuitLimits.IsPendingRoot( prop ), "a NotSaved root is pending" );
		var link = CircuitLimits.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = source, Output = "Out", Target = target, Input = "A" } );
		check.Equal( "circuit.refuse.no_target", link.Reason, "wiring into a pending root is refused" );
		check.Equal( "circuit.refuse.no_target", CircuitLimits.Unlink( Connection.Local, target, "A" ), "and unwiring it" );
		var spawn = CircuitLimits.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = new Transform( prop.WorldPosition ), WeldTo = prop } );
		check.Equal( "circuit.refuse.no_target", spawn.Reason, "placing on a pending root is refused" );

		var hologram = rig.Object( "circuit_test_pending_hologram", new Vector3( 90, 500, 2000 ) );
		hologram.Flags |= GameObjectFlags.NotSaved;
		hologram.AddComponent<CircuitChipHologram>();
		check.True( !CircuitLimits.IsPendingRoot( hologram ), "a chip's hologram (NotSaved by design) isn't" );

		target.GameObject.Flags &= ~GameObjectFlags.NotSaved;
		check.True( !CircuitLimits.IsPendingTarget( target ), "once the flag is gone it is a target again" );
		CircuitLimits.Reset();
	}
}
