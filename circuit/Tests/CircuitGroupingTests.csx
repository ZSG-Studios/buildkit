/// <summary>
/// Grouping: wiring two gates welded to one plate makes no pair (they are joint-grouped, the way
/// the Duplicator walks a contraption); two unjointed roots get exactly one tagged, stamped pair
/// however many wires run between them; gates welded only to the world still get one; a pair
/// anybody made counts; a stock wire and a Circuit pair leave each other alone, in both
/// directions; and a 64-root hub's sweep stays inside GroupChecksPerTick a step.
/// </summary>
public static class CircuitGroupingTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		try
		{
			Jointed( check, rig );
			WorldWelded( check, rig );
			StockPair( check, rig );
			StampGuard( check, rig );
			Hijacked( check, rig );
			Hub( check, rig, policy, state );
			BetweenTicks( check, rig, state );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	static void BetweenTicks( CircuitCheck check, CircuitTestRig rig, CircuitSystemState state )
	{
		var a = Plate( rig, "circuit_test_between_ticks_a", new Vector3( 0, 1400, 0 ) );
		var b = Plate( rig, "circuit_test_between_ticks_b", new Vector3( 60, 1400, 0 ) );
		var clock = new double[] { 1000.0 };
		var previous = CircuitClock.State().Override;
		CircuitClock.State().Override = () =>
		{
			clock[0] += 0.0625;
			return clock[0];
		};
		try
		{
			state.GroupChecks = 0;
			state.Grouping.Clear();
			state.Grouping.Begin( 0.25, false );
			CircuitGrouping.Ensure( a, b );
			check.True( CircuitGrouping.HasPair( a, b, null ), "a between-tick check makes the pair" );
			check.Equal( 0.0, state.Grouping.Spent, "a between-tick check does not spend the old window" );
			check.Equal( 0.0625, state.Grouping.Pending, "the next window carries the check's cost once" );
		}
		finally
		{
			CircuitClock.State().Override = previous;
		}
	}

	// Two gates welded to one plate: joint-grouped, no pair, and the same grouping a contraption
	// walk accepts.
	static void Jointed( CircuitCheck check, CircuitTestRig rig )
	{
		var plate = Plate( rig, "circuit_test_group_plate", new Vector3( 0, 900, 0 ) );
		var a = OnPlate( rig, "gate.add", plate, new Vector3( 0, 900, 4 ) );
		var b = OnPlate( rig, "gate.negate", plate, new Vector3( 30, 900, 4 ) );
		check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired two gates on one plate" );
		check.True( CircuitGrouping.JointGrouped( a.GameObject.Root, b.GameObject.Root ), "the roots are joint-grouped" );
		check.True( PairUnder( a.GameObject.Root ) is null && PairUnder( b.GameObject.Root ) is null, "no pair is made for joint-grouped roots" );
		check.True( b.WireInto( "A" ).IsLive, "the wire is live with no pair at all" );

		// The same walk Sandbox's Duplicator accepts: BlueprintSelector follows Joint components
		// (the physics joint sets fill a frame later), and both end at the plate.
		var builderNeighbours = 0;
		foreach ( var joint in a.GameObject.Components.GetAll<Joint>( FindMode.EverythingInSelf ) )
		{
			if ( joint.Body?.Root == plate.Root ) builderNeighbours++;
		}

		check.True( builderNeighbours > 0, "a contraption walk finds the plate from the gate" );
	}

	// Gates welded only to the world: the world isn't a groupable neighbour, so they still get one pair.
	static void WorldWelded( CircuitCheck check, CircuitTestRig rig )
	{
		var world = rig.Object( "circuit_test_group_world", new Vector3( 200, 900, 0 ) );
		world.Tags.Add( "world" );
		var a = Welded( rig, "gate.add", world, new Vector3( 200, 900, 4 ) );
		var b = Welded( rig, "gate.negate", world, new Vector3( 230, 900, 4 ) );
		check.True( !CircuitGrouping.JointGrouped( a.GameObject.Root, b.GameObject.Root ), "a world weld groups nothing" );
		check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired" );
		check.True( PairUnder( a.GameObject.Root ).IsValid(), "the pair is made" );
	}

	// A ManualLink pair somebody else made (a stock wire's pair) counts as grouping: no second pair.
	static void StockPair( CircuitCheck check, CircuitTestRig rig )
	{
		var a = rig.Spawn( "gate.add", new Vector3( 400, 900, 0 ) );
		var b = rig.Spawn( "gate.negate", new Vector3( 430, 900, 0 ) );
		var first = new GameObject( a.GameObject.Root, true, "link" );
		var second = new GameObject( b.GameObject.Root, true, "link" );
		rig.Keep( first );
		rig.Keep( second );
		first.AddComponent<ManualLink>().Body = second;
		second.AddComponent<ManualLink>().Body = first;

		check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired over an existing pair" );
		check.True( PairUnder( a.GameObject.Root ) is null, "no Circuit pair: the existing pair groups them" );
	}

	// The stamp guard, both ways: a stock connection between roots with a Circuit pair leaves the
	// pair alone (the stamp marks it taken), and destroying the Circuit pair doesn't cut the stock
	// wire. A hijacked legacy pair (a real stock wire stamped onto it) is never released by
	// removing the last Circuit wire.
	static void StampGuard( CircuitCheck check, CircuitTestRig rig )
	{
		var a = rig.Spawn( "gate.add", new Vector3( 600, 900, 0 ) );
		var b = rig.Spawn( "gate.negate", new Vector3( 630, 900, 0 ) );
		check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired" );
		var pair = PairUnder( a.GameObject.Root );
		var manual = pair?.Components.Get<ManualLink>( FindMode.EverythingInSelf );

		// A stock wire, as Sandbox's link tool makes it: its own pair, stamped, plus the connection.
		var stockFirst = new GameObject( a.GameObject.Root, true, "link" );
		var stockSecond = new GameObject( b.GameObject.Root, true, "link" );
		rig.Keep( stockFirst );
		rig.Keep( stockSecond );
		var stockManual = stockFirst.AddComponent<ManualLink>();
		stockManual.Body = stockSecond;
		stockSecond.AddComponent<ManualLink>().Body = stockFirst;
		stockManual.SignalSource = a;
		stockManual.SignalOutputId = "Out";
		stockManual.SignalTarget = b;
		stockManual.SignalInputId = "A";

		// Sandbox's stamp looks for an unstamped pair between the roots; Circuit's is stamped, so
		// it is skipped and stays stamped.
		check.True( CircuitGrouping.IsStamped( manual ), "Circuit's pair is still stamped next to the stock wire" );
		rig.Run( 1, 0 );
		check.True( PairUnder( a.GameObject.Root ) == pair, "the stock wire doesn't remove or replace Circuit's pair" );

		// Destroying Circuit's pair (last wire removed) leaves the stock wire on.
		check.True( CircuitWiring.Unlink( Connection.Local, b, "A" ) is null, "unwired" );
		rig.Run( 2, 0 );
		check.True( !pair.IsValid() || pair.IsDestroyed, "Circuit's pair is released" );
		check.True( stockFirst.IsValid() && !stockFirst.IsDestroyed && !string.IsNullOrEmpty( stockManual.SignalOutputId ), "the stock wire's pair survives" );
	}

	// A legacy pair hijacked by a real stock stamp: migrating or removing the last Circuit wire
	// keeps the pair (and the stock wire on it).
	static void Hijacked( CircuitCheck check, CircuitTestRig rig )
	{
		var a = rig.Spawn( "gate.add", new Vector3( 800, 900, 0 ) );
		var b = rig.Spawn( "gate.negate", new Vector3( 830, 900, 0 ) );
		var pair = new GameObject( a.GameObject.Root, false, "circuit_link" );
		var partner = new GameObject( b.GameObject.Root, false, "circuit_link" );
		rig.Keep( pair );
		rig.Keep( partner );
		var manual = pair.AddComponent<ManualLink>();
		manual.Body = partner;
		partner.AddComponent<ManualLink>().Body = pair;
		pair.Enabled = true;
		partner.Enabled = true;

		check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired" );
		var wire = b.WireInto( "A" );
		wire.Format = 0;
		wire.Link = pair;

		// Sandbox's stamp hijacks the unstamped legacy pair for a real wire.
		manual.SignalSource = a;
		manual.SignalOutputId = "Out";
		manual.SignalTarget = b;
		manual.SignalInputId = "A";

		check.True( CircuitWiring.Unlink( Connection.Local, b, "A" ) is null, "the last Circuit wire removed" );
		rig.Run( 2, 0 );
		check.True( pair.IsValid() && !pair.IsDestroyed, "the hijacked pair is not released" );
		check.True( !string.IsNullOrEmpty( manual.SignalOutputId ), "and the stock wire on it is intact" );
	}

	// 64 roots wired to one hub: one pair per root pair (65 pairs, not 128 objects per wire), and
	// every sweep step's grouping work stays inside GroupChecksPerTick.
	static void Hub( CircuitCheck check, CircuitTestRig rig, CircuitPolicySettings policy, CircuitSystemState state )
	{
		var hub = rig.Spawn( "gate.add", new Vector3( 1000, 900, 0 ) );
		var spokes = new List<CircuitComponent>();
		for ( var i = 0; i < 64; i++ )
		{
			var spoke = rig.Spawn( "gate.negate", new Vector3( 1000 + (i % 8) * 30, 900 + (i / 8) * 30, 0 ) );
			check.True( rig.Wire( hub, "Out", spoke, "A" ) is null, $"spoke {i} wired" );
			spokes.Add( spoke );
		}

		var pairs = 0;
		foreach ( var child in hub.GameObject.Root.Children )
		{
			if ( child.IsValid() && child.Tags.Has( CircuitGrouping.Tag ) ) pairs++;
		}

		// Wiring between steps spends the grouping lane's check budget; the sweep gives the rest
		// their pairs over the next steps, at most GroupChecksPerTick checks and GroupMsPerTick a
		// step (making a pair costs about a millisecond and a half — two new objects — so settle
		// without a fixed step count).
		policy.GroupChecksPerTick = 32;
		check.True( pairs <= 64, "no more than one pair per spoke so far" );
		for ( var i = 0; i < 90 && pairs < 64; i++ )
		{
			CircuitSystem.Step( 0 );
			check.True( state.GroupChecks <= policy.GroupChecksPerTick, $"step {i}: {state.GroupChecks} checks, within GroupChecksPerTick" );
			check.True( state.Grouping.Within( 0.5 ), $"step {i}: the grouping lane is within its limit plus one item" );

			pairs = 0;
			foreach ( var child in hub.GameObject.Root.Children )
			{
				if ( child.IsValid() && child.Tags.Has( CircuitGrouping.Tag ) ) pairs++;
			}
		}

		check.Equal( 64, pairs, "one pair per spoke (64, not 128 per-wire objects per wire)" );

		// Settled: with nothing changing, the re-ensures are cheap lookups and stay inside the cap.
		for ( var i = 0; i < 2; i++ )
		{
			CircuitSystem.Step( 0 );
			check.True( state.GroupChecks <= policy.GroupChecksPerTick, $"settled step {i}: within GroupChecksPerTick" );
			check.Equal( 0, state.GroupPairs, $"settled step {i}: no pairs left to make" );
		}
	}

	// A plate-like root (a box with a frozen body) for gates to be welded to.
	static GameObject Plate( CircuitTestRig rig, string name, Vector3 position )
	{
		var go = rig.Object( name, position );
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = Model.Cube.Bounds.Size;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		return go;
	}

	// A gate object welded to the plate's root (the joint names the plate directly, as a placed
	// gate's joint names the prop it sits on).
	static CircuitComponent OnPlate( CircuitTestRig rig, string id, GameObject plate, Vector3 position )
	{
		var component = rig.Spawn( id, position );
		var joint = component.GameObject.AddComponent<FixedJoint>();
		joint.Body = plate;
		joint.EnableCollision = false;
		return component;
	}

	// A gate object welded to a world-tagged root.
	static CircuitComponent Welded( CircuitTestRig rig, string id, GameObject world, Vector3 position )
	{
		return OnPlate( rig, id, world, position );
	}

	// The tagged pair under a root, or null.
	static GameObject PairUnder( GameObject root )
	{
		foreach ( var child in root.Children )
		{
			if ( child.IsValid() && !child.IsDestroyed && child.Tags.Has( CircuitGrouping.Tag ) ) return child;
		}

		return null;
	}
}
