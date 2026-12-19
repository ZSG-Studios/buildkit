/// <summary>
/// Legacy-wire migration: a component's format-0 wires become data wires a few a step once its
/// root has settled (MigrateAfterSeconds, two unchanged sweep visits) — an unjointed pair is
/// adopted as the roots' group pair (beam off, tag and stamp on), a joint-grouped pair is
/// destroyed, and a pair carrying a real stock wire is kept whole. MigrationsPerTick holds per
/// step, and a root that keeps changing holds the migration until it settles.
/// </summary>
public static class CircuitMigrationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		try
		{
			policy.MigrateAfterSeconds = 0;
			policy.PruneComponentsPerTick = 0; // every component every visit
			Adopted( check, rig, policy );
			Jointed( check, rig );
			StockKept( check, rig );
			Capped( check, rig, policy );
			Held( check, rig );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	// A legacy wire between unjointed roots: its pair is adopted (tagged, stamped, beam gone).
	// (Migration runs inside every Step; Settle's steps migrate once the root has settled.)
	static void Adopted( CircuitCheck check, CircuitTestRig rig, CircuitPolicySettings policy )
	{
		var a = rig.Spawn( "gate.add", new Vector3( 0, 1100, 0 ) );
		var b = rig.Spawn( "gate.negate", new Vector3( 30, 1100, 0 ) );
		var wire = LegacyWire( check, rig, a, b, "A" );
		rig.Feed( a, "A", 1.0 );
		Settle( rig, 3 );

		check.Equal( 1, wire.Format, "the wire is data now" );
		check.True( wire.Link is null, "and carries no link" );
		check.True( b.WireInto( "A" ) == wire && wire.IsLive, "still the same live wire" );
		check.Equal( -1.0, CircuitTestRig.Number( b ), "and it still delivers" );

		var pair = PairUnder( b.GameObject.Root );
		var manual = pair?.Components.Get<ManualLink>( FindMode.EverythingInSelf );
		check.True( pair.IsValid() && pair.Tags.Has( CircuitGrouping.Tag ), "the old pair is the roots' group pair now" );
		check.True( CircuitGrouping.IsStamped( manual ), "and it is sentinel-stamped" );
		check.True( pair?.Components.Get<CircuitWireBeam>( FindMode.EverythingInSelf ) is null, "its beam is gone" );
		check.True( manual?.Body.IsValid() == true && manual.Body.Root == a.GameObject.Root, "and it points at the source root" );
		check.True( manual?.Body.Tags.Has( CircuitGrouping.Tag ) == true, "both ends tagged" );
	}

	// A legacy wire between joint-grouped roots: the pair is destroyed, not adopted.
	static void Jointed( CircuitCheck check, CircuitTestRig rig )
	{
		var plate = Plate( rig, "circuit_test_mig_plate", new Vector3( 0, 1200, 0 ) );
		var a = Welded( rig, "gate.add", plate, new Vector3( 0, 1200, 4 ) );
		var b = Welded( rig, "gate.negate", plate, new Vector3( 30, 1200, 4 ) );
		var wire = LegacyWire( check, rig, a, b, "A" );
		var pair = wire.Link;
		Settle( rig, 3 );

		check.Equal( 1, wire.Format, "migrated" );
		check.True( wire.IsLive, "and live with no pair" );
		check.True( !pair.IsValid() || pair.IsDestroyed, "the redundant pair is gone" );
	}

	// A legacy pair that carries a real stock wire (a hijack, or a player's stock wire between the
	// same roots) is kept whole, untagged and unstamped.
	static void StockKept( CircuitCheck check, CircuitTestRig rig )
	{
		var a = rig.Spawn( "gate.add", new Vector3( 0, 1300, 0 ) );
		var b = rig.Spawn( "gate.negate", new Vector3( 30, 1300, 0 ) );
		var wire = LegacyWire( check, rig, a, b, "A" );
		var pair = wire.Link;
		var manual = pair.Components.Get<ManualLink>( FindMode.EverythingInSelf );
		manual.SignalSource = a;
		manual.SignalOutputId = "Out";
		manual.SignalTarget = b;
		manual.SignalInputId = "A";
		Settle( rig, 3 );

		check.Equal( 1, wire.Format, "the wire migrated" );
		check.True( pair.IsValid() && !pair.IsDestroyed, "the pair carrying the stock wire stays" );
		check.True( !pair.Tags.Has( CircuitGrouping.Tag ), "untagged" );
		check.True( !CircuitGrouping.IsStamped( manual ), "unstamped" );
		check.True( string.Equals( manual.SignalOutputId, "Out", StringComparison.OrdinalIgnoreCase ), "the stock wire is intact" );
	}

	// MigrationsPerTick wires a step, not all at once (migration also runs inside every Step, so
	// the test counts the wires each step migrates, not which call did it).
	static void Capped( CircuitCheck check, CircuitTestRig rig, CircuitPolicySettings policy )
	{
		policy.MigrationsPerTick = 1;
		var a = rig.Spawn( "gate.add", new Vector3( 0, 1400, 0 ) );
		var b = rig.Spawn( "gate.add", new Vector3( 30, 1400, 0 ) );
		var c = rig.Spawn( "gate.negate", new Vector3( 60, 1400, 0 ) );
		var wires = new List<CircuitWire>
		{
			LegacyWire( check, rig, a, b, "A" ),
			LegacyWire( check, rig, a, b, "B" ),
			LegacyWire( check, rig, a, c, "A" )
		};

		var done = 0;
		for ( var i = 0; i < 6 && done < wires.Count; i++ )
		{
			var before = wires.Count( x => x.Format >= 1 );
			Settle( rig, 1 );
			done = wires.Count( x => x.Format >= 1 );
			check.True( done - before <= 1, $"step {i}: at most MigrationsPerTick (1) wire a step" );
		}

		check.Equal( wires.Count, done, "all migrated, one a step" );
		check.True( wires.All( x => x.IsLive ), "and all still live" );
	}

	// A root that keeps changing holds its migration until it has settled for two visits.
	static void Held( CircuitCheck check, CircuitTestRig rig )
	{
		var a = rig.Spawn( "gate.add", new Vector3( 0, 1500, 0 ) );
		var b = rig.Spawn( "gate.negate", new Vector3( 30, 1500, 0 ) );
		var wire = LegacyWire( check, rig, a, b, "A" );

		// One sweep visit per cycle, then something new under the root that carries the wire: the
		// stamp never repeats, so nothing settles and nothing migrates.
		for ( var i = 0; i < 4; i++ )
		{
			Settle( rig, 1 );
			rig.Object( $"circuit_test_mig_churn_{i}" ).SetParent( b.GameObject.Root );
			CircuitWireMigration.Step( false );
			check.Equal( 0, wire.Format, $"visit {i}: still legacy while the root keeps changing" );
		}

		// Settled: the next visit verifies, the one after migrates.
		Settle( rig, 3 );
		check.Equal( 1, wire.Format, "migrated once the root settled" );
		check.True( wire.IsLive, "and live" );
	}

	// A format-0 wire with a real old-style pair (children, ManualLinks, a beam) on both roots.
	// The pair this build's wiring made is removed first, so the scene looks like an old build's
	// load: per-wire pairs only, no group pair.
	static CircuitWire LegacyWire( CircuitCheck check, CircuitTestRig rig, CircuitComponent source, CircuitComponent target, string input )
	{
		check.True( rig.Wire( source, "Out", target, input ) is null, "wired" );
		var wire = target.WireInto( input );

		var auto = PairUnder( source.GameObject.Root );
		if ( auto.IsValid() )
		{
			var partner = auto.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			if ( partner.IsValid() ) partner.DestroyImmediate();
			auto.DestroyImmediate();
		}

		var targetLink = new GameObject( target.GameObject.Root, false, "circuit_link" );
		var sourceLink = new GameObject( source.GameObject.Root, false, "circuit_link" );
		rig.Keep( targetLink );
		rig.Keep( sourceLink );
		var targetManual = targetLink.AddComponent<ManualLink>();
		targetManual.Body = sourceLink;
		sourceLink.AddComponent<ManualLink>().Body = targetLink;
		targetLink.AddComponent<CircuitWireBeam>();
		targetLink.Enabled = true;
		sourceLink.Enabled = true;

		wire.Format = 0;
		wire.Link = targetLink;
		return wire;
	}

	// Lets the sweep visit everything <paramref name="times"/> times.
	static void Settle( CircuitTestRig rig, int times )
	{
		for ( var i = 0; i < times; i++ ) CircuitSystem.Step( 0 );
	}

	// A plate-like root for gates to be welded to.
	static GameObject Plate( CircuitTestRig rig, string name, Vector3 position )
	{
		var go = rig.Object( name, position );
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = Model.Cube.Bounds.Size;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		return go;
	}

	static CircuitComponent Welded( CircuitTestRig rig, string id, GameObject plate, Vector3 position )
	{
		var component = rig.Spawn( id, position );
		var joint = component.GameObject.AddComponent<FixedJoint>();
		joint.Body = plate;
		joint.EnableCollision = false;
		return component;
	}

	static GameObject PairUnder( GameObject root )
	{
		foreach ( var child in root.Children )
		{
			if ( child.IsValid() && !child.IsDestroyed && child.Tags.Has( CircuitGrouping.Tag ) ) return child;
		}

		return null;
	}
}
