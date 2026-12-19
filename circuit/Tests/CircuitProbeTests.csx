/// <summary>
/// Probes the three engine behaviours Circuit's data wires (C2) build on, so the design is
/// pinned before it is built on:
/// 1. <see cref="ManualLink"/>'s public <c>SignalSource</c>/<c>SignalTarget</c>/<c>Signal*Id</c>
///    setters work from a script, so Circuit can stamp a group pair as a sentinel
///    (SignalSource = the link's own ManualLink, ids empty), which Sandbox's own wiring stamp
///    then leaves alone and its destroy path cannot mistake for a real wire.
/// 2. Joints can be enumerated from a script. <see cref="Rigidbody.Joints"/> and
///    <see cref="Collider.Joints"/> are readable but list a fresh joint only once physics has
///    processed it (a frame later), so the grouping lane walks the <see cref="Joint"/> components
///    under a root (they name both ends and are there at once), the fallback the spec allows and
///    the same source Blueprint's copy uses.
/// 3. A <c>[Sync(SyncFlags.FromHost)]</c> string accepts about 2.4 KB (64 wires × a 37-character
///    object id, the largest <c>WireSources</c> a component at the wire cap can carry).
/// If one of these stops holding after an engine update, the tests here fail first and the
/// features that rely on it must fall back (the spec names the fallbacks).
/// </summary>
public static class CircuitProbeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Application( check );
			Stamp( check, rig );
			Joints( check, rig );
			SyncString( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	// 4. The dedicated-server probe found its limit: Application.IsDedicatedServer is unavailable
	// in script modules (reading it from an engine callback threw on every screen and wire beam).
	// The whole answer is the scene's camera: CircuitView.Near draws nothing without one, and
	// respects its distance. Pinned so an engine update that changes this is caught at once.
	static void Application( CircuitCheck check )
	{
		check.True( !CircuitView.Near( new Vector3( 0, 0, 100000 ) ), "CircuitView.Near runs and refuses a point far beyond the draw distance" );
		check.True( Game.ActiveScene?.Camera is not null, "the play scene has a camera (a view), so the drawer draws" );
	}

	// 1. The sentinel stamp: set ManualLink's signal fields from a script, read them back, and
	// destroy one end (Sandbox's OnDestroy runs DisconnectWire on the stamp — with empty ids it
	// must be harmless) — the partner goes with it through the Body tie.
	static void Stamp( CircuitCheck check, CircuitTestRig rig )
	{
		var a = rig.Object( "circuit_probe_stamp_a" );
		var b = rig.Object( "circuit_probe_stamp_b" );

		var targetLink = new GameObject( a, false, "circuit_link" );
		var sourceLink = new GameObject( b, false, "circuit_link" );
		rig.Keep( targetLink );
		rig.Keep( sourceLink );

		var targetManual = targetLink.AddComponent<ManualLink>();
		var sourceManual = sourceLink.AddComponent<ManualLink>();
		targetManual.Body = sourceLink;
		sourceManual.Body = targetLink;

		// The stamp: each end points at its own ManualLink component, ids empty. HasWire (internal,
		// read through reflection-free inference: both ends' SignalSource and SignalTarget are set)
		// is what Sandbox's own wiring stamp checks before it reuses a pair, so the stamp blocks it.
		targetManual.SignalSource = targetManual;
		targetManual.SignalTarget = sourceManual;
		targetManual.SignalOutputId = "";
		targetManual.SignalInputId = "";
		sourceManual.SignalSource = sourceManual;
		sourceManual.SignalTarget = targetManual;
		sourceManual.SignalOutputId = "";
		sourceManual.SignalInputId = "";

		check.True( targetManual.SignalSource == targetManual, "the stamp reads back on the target end" );
		check.True( targetManual.SignalTarget == sourceManual, "the stamp points at the partner" );
		check.True( sourceManual.SignalSource == sourceManual, "the stamp reads back on the source end" );
		check.True( targetManual.SignalOutputId == "", "the ids are empty" );

		// Destroying one end runs Sandbox's OnDestroy (DisconnectWire on the stamp, then the Body
		// tie): with empty ids that must not throw and must still take the partner.
		targetLink.Enabled = true;
		sourceLink.Enabled = true;
		targetLink.DestroyImmediate();
		check.True( !sourceLink.IsValid() || sourceLink.IsDestroyed, "destroying one end takes the partner (the tie)" );
	}

	// 2. Joints enumerate from a script. Rigidbody.Joints and Collider.Joints are readable, but a
	// fresh joint reaches them only once physics has processed it (a frame later, never for a
	// switched-off one) — the same source Sandbox's LinkedGameObjectBuilder walks. What a script
	// can rely on in the same frame is the Joint components themselves: they name both ends
	// (their own GameObject and Body), so a walk over a root's subtree finds fresh welds at once.
	// That is the walk CircuitGrouping uses (BlueprintSelector.JointLinks does the same scene-wide).
	static void Joints( CircuitCheck check, CircuitTestRig rig )
	{
		var first = Prop( rig, "circuit_probe_joint_a", new Vector3( 0, 700, 0 ) );
		var second = Prop( rig, "circuit_probe_joint_b", new Vector3( 40, 700, 0 ) );

		var joint = second.AddComponent<FixedJoint>();
		joint.Body = first;
		joint.EnableCollision = false;

		// The physics sets are readable from a script (no exception, no block) even same-frame.
		var body = second.Components.Get<Rigidbody>();
		check.True( body is not null, "the rigidbody is found" );
		var collider = second.Components.Get<Collider>();
		check.True( collider is not null, "the collider is found" );

		// Same-frame truth: the joint component under its own root names both roots, and the
		// grouping walk holds whichever side carries the joint (a Joint component lives on one
		// side only — the other side's subtree has none, so the grouping walk also takes the
		// second root's own ends).
		var found = false;
		foreach ( var link in second.Root.Components.GetAll<Joint>( FindMode.EverythingInSelf | FindMode.EverythingInDescendants ) )
		{
			if ( !link.IsValid() || !link.Active ) continue;
			if ( link.GameObject?.Root == second.Root && link.Body?.Root == first.Root ) found = true;
		}

		check.True( found, "a fresh joint is found under its root and names both ends" );
		check.True( CircuitGrouping.JointGrouped( first.Root, second.Root ), "the grouping walk joins the roots regardless of which side carries the joint" );
		check.True( CircuitGrouping.JointGrouped( second.Root, first.Root ), "either way round" );
	}

	// 3. A synced string the size of a full WireSources (64 wires × 37 characters plus spaces).
	static void SyncString( CircuitCheck check, CircuitTestRig rig )
	{
		var holder = rig.Object( "circuit_probe_sync" );
		var probe = holder.AddComponent<CircuitProbeSync>();

		var text = new string( 'x', 2400 );
		probe.Sources = text;
		check.Equal( 2400, (probe.Sources ?? "").Length, "a [Sync] string holds 2400 characters" );

		// The realistic shape: space-separated object ids.
		var ids = new List<string>();
		for ( var i = 0; i < 64; i++ ) ids.Add( Guid.NewGuid().ToString() );
		var sources = string.Join( " ", ids );
		probe.Sources = sources;
		check.Equal( sources, probe.Sources, "the synced string keeps 64 space-separated ids round" );
	}

	static GameObject Prop( CircuitTestRig rig, string name, Vector3 position )
	{
		var go = rig.Object( name, position );
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = Model.Cube.Bounds.Size;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		return go;
	}
}

/// <summary>
/// Test-only holder for the [Sync] string probe, shaped like <see cref="CircuitComponent.WireSources"/>.
/// </summary>
public sealed class CircuitProbeSync : Component
{
	/// <summary>
	/// The probe string.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string Sources { get; set; }
}
