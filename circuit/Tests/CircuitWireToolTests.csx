/// <summary>
/// The wire tool rebuilt around click-to-connect. The pick: the marker a ray passes through wins
/// (the nearest when two overlap), none when the ray misses by more than the tolerance. The
/// layout: outputs in the lower row, inputs in the upper one, spread around the middle. The
/// flow: output-then-input and input-then-output make the same wire, a second port whose kind
/// doesn't fit is refused before anything is sent, clicking the same port or reload cancels and
/// leaves nothing behind, and right-click unwires one port's wires and no others. The hints:
/// each step has one and every hint is a circuit. phrase. The ends: the host's synced list names
/// both directions, and the listing line reads the other end's part and port.
/// </summary>
public static class CircuitWireToolTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		Pick( check );
		Flow( check );
		DoorChoices( check );
		Hints( check );
		return check.Result();
	}

	static void DoorChoices( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		var root = new Sandbox.UI.Panel();
		try
		{
			var holder = rig.Object( "wire_door_choices" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitWireTool>( false );
			var source = rig.Spawn( "gate.not" );
			var other = rig.Spawn( "gate.not" );
			var door = rig.Object( "wire_choice_door" ).AddComponent<CircuitDoorDevice>();
			door.CatalogId = "control.door";
			var input = door.Ports.FindInput( "Open" );
			var output = other.Ports.FindOutput( "Out" );
			var wire = new CircuitWire { Format = 1, Source = source, Output = "Out", Input = "Open" };
			door.Wires.Add( wire );
			door.WiredInputs = ",Open,";
			door.WireEnds = "in:Open=" + source.GameObject.Id + "/Out";
			tool.FollowAim = true;
			tool.Aim( new ToolMode.SelectionPoint { GameObject = door.GameObject, LocalTransform = new Transform() } );
			var sheet = new CircuitWireToolSheet( tool );
			root.AddChild( sheet );
			check.True( tool.Combine == CircuitCombine.Single &&
				sheet.Descendants.Count( p => p.HasClass( "wire-input-mode" ) ) == 3 &&
				sheet.Descendants.Any( p => p.HasClass( "wire-replace-warning" ) ), "occupied Open offers First, Any and All with Single replacement warning" );
			check.True( !sheet.Descendants.Any( p => p.HasClass( "wire-combine" ) ), "Single with no chosen input keeps Combine inputs out of the list" );
			wire.Combine = CircuitCombine.Any;
			door.WireModes = "Open=1";
			sheet.Tick();
			check.True( sheet.Descendants.Count( p => p.HasClass( "wire-input-mode" ) ) == 1 &&
				!sheet.Descendants.Any( p => p.HasClass( "wire-replace-warning" ) ), "combined Open offers its current mode only" );
			tool.PressPort( other, output );
			check.True( !tool.WouldConnect( door, input ) && !tool.PressPort( door, input ) &&
				tool.PendingPort == output, "Single cannot replace Any and retains the pending output" );
			tool.Combine = CircuitCombine.Any;
			check.True( tool.WouldConnect( door, input ), "matching Any accepts the second source" );
			tool.CancelWire();
			tool.PressPort( door, input );
			sheet.Tick();
			check.True( sheet.Descendants.Count( p => p.HasClass( "wire-combine" ) ) == 4 &&
				!sheet.Descendants.Any( p => p.HasClass( "wire-input-mode" ) ), "a chosen input shows Combine inputs once" );
			tool.Combine = CircuitCombine.All;
			check.True( !tool.WouldConnect( other, output ) && !tool.PressPort( other, output ) &&
				tool.PendingPort == input && door.Wires.Count == 1 && door.Wires[0] == wire, "input-first mismatch preserves the draft and wire" );
			tool.Combine = CircuitCombine.Any;
			check.True( tool.WouldConnect( other, output ), "input-first retry accepts Any" );
			tool.CancelWire();
			door.Wires.Clear();
		}
		finally
		{
			root.Delete( true );
			rig.Dispose();
		}
	}

	// Exercise the actual tool trace, including hosts where TraceSelect has no selection
	// for a detached tool. The nearest solid must block the gate.
	static void TraceBody( CircuitCheck check, CircuitTestRig rig, Player player, CircuitWireTool tool )
	{
		var ray = player.EyeTransform.ForwardRay;
		var surface = new Transform( ray.Project( 54f ), Rotation.LookAt( -ray.Forward ) );
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = surface } );
		var body = rig.Keep( result.Object );
		check.True( result.Ok && body.IsValid(), "place a gate in front of the tool" );
		if ( !body.IsValid() ) return;

		body.NetworkSpawn( true, null );
		var gate = body.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		var blocker = rig.Object( "circuit_test_wire_blocker", ray.Project( 28f ) );
		blocker.AddComponent<BoxCollider>().Scale = new Vector3( 12f, 12f, 12f );
		tool.OnControl();
		check.True( tool.Aimed is null && tool.AimedPort is null, "a closer solid blocks selection" );
		blocker.DestroyImmediate();
		var trace = Game.ActiveScene.Trace.Ray( ray.Position, ray.Project( 180f ) ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		var hitName = trace.GameObject.IsValid() ? trace.GameObject.Name : "<none>";
		check.True( trace.GameObject == body, $"the physical ray reaches the gate (hit={hitName}, distance={trace.Distance})" );

		tool.OnControl();
		check.True( tool.Aimed == gate && tool.AimedPort == gate.Ports.FindOutput( "Out" ), "aim selects the visible gate output" );
		tool.PressPort( tool.Aimed, tool.AimedPort );
		check.True( tool.Connecting, "selected gate starts a connection" );
		tool.OnControl();
		tool.PressPort( tool.Aimed, tool.AimedPort );
		check.True( !tool.Connecting, "selecting the same gate again cancels" );
		tool.OnControl();
		check.True( tool.Aimed == gate && tool.AimedPort == gate.Ports.FindOutput( "Out" ), "gate can be selected again" );
		blocker = rig.Object( "circuit_test_wire_cover", ray.Project( 28f ) );
		blocker.AddComponent<BoxCollider>().Scale = new Vector3( 12f, 12f, 12f );
		tool.OnControl();
		check.True( tool.Aimed is null && tool.AimedPort is null, "a blocker clears the remembered gate" );
		blocker.DestroyImmediate();
		body.DestroyImmediate();
		tool.Aim( default );
	}

	// The pure pick and layout: no scene, just ports and maths.
	static void Pick( CircuitCheck check )
	{
		var ports = new CircuitPorts();
		ports.Input( "A", CircuitType.Number );
		ports.Input( "B", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number );

		var markers = new List<CircuitPortMarker>();
		CircuitPortPick.Build( ports, markers );
		check.Equal( 3, markers.Count, "one marker per port" );
		check.True( markers[0].Port == ports.Outputs[0] && markers[0].Row == 0, "outputs sit in the lower row" );
		check.True( markers[1].Port == ports.Inputs[0] && markers[1].Row == 1, "inputs sit in the upper row" );

		var ends = new List<CircuitWireEnd>();
		foreach ( var marker in markers )
		{
			var input = marker.Port.IsInput;
			var prefix = (input ? "in:" : "out:") + marker.Port.Id + "=";
			var other = (input ? "out:" : "in:") + marker.Port.Id + "=";
			CircuitWireEnds.Parse( prefix + "first/A " + prefix + "second/B", input, ends );
			marker.ReadEnds( ends );
			check.True( marker.Wired && marker.Multiple, "shared port keeps its dot and requires an individual choice" );
			CircuitWireEnds.Parse( prefix + "first/A " + other + "second/B", input, ends );
			marker.ReadEnds( ends );
			check.True( marker.Wired && !marker.Multiple, "one remaining end permits direct removal" );
			CircuitWireEnds.Parse( other + "second/B", input, ends );
			marker.ReadEnds( ends );
			check.True( !marker.Wired && !marker.Multiple, "same name on the opposite side does not mark this port" );
		}

		CircuitPortPick.Place( markers, new Vector3( 0, 0, 100 ), Rotation.Identity, 5f );
		check.Near( 114f, markers[0].Position.z, 0.01f, "the output row floats above the part's top face" );
		check.Near( 127f, markers[1].Position.z, 0.01f, "the input row above it" );
		check.Near( 15f, MathF.Abs( markers[1].Position.y - markers[2].Position.y ), 0.01f, "the row spreads its ports apart" );
		check.Near( 7.5f, MathF.Abs( markers[1].Position.y ), 0.01f, "evenly around the middle" );
		check.Near( 0f, markers[0].Position.y, 0.01f, "a lone port sits in the middle" );

		// The ray through a marker picks it; the nearest wins when two overlap; a ray that misses
		// everything by more than the tolerance picks nothing.
		var through = CircuitPortPick.Pick( markers, new Ray( Vector3.Zero, new Vector3( 0, 0, 1 ) ) );
		check.True( through == markers[0], "the marker under the crosshair is picked" );

		var near = new List<CircuitPortMarker>
		{
			new CircuitPortMarker { Port = ports.Inputs[0], Position = new Vector3( 0, 0, 100 ) },
			new CircuitPortMarker { Port = ports.Inputs[1], Position = new Vector3( 0.6f, 0, 100 ) }
		};
		var won = CircuitPortPick.Pick( near, new Ray( Vector3.Zero, new Vector3( 0, 0, 1 ) ) );
		check.True( won == near[0], "the nearest marker wins when two overlap" );

		var miss = CircuitPortPick.Pick( markers, new Ray( Vector3.Zero, new Vector3( 1, 0, 0 ) ) );
		check.True( miss is null, "a ray that misses by more than the tolerance picks nothing" );

		check.True( CircuitPortPick.SignalColour( CircuitType.Number ) == "#6fc3ff", "each kind has its signal colour" );
	}

	// The whole flow on the host, through a tool on the local player the way the other tool tests
	// hold one: its host RPCs run the action chain for real.
	static void Travel( CircuitCheck check, CircuitWireTool tool, CircuitComponent part )
	{
		var markers = new List<CircuitPortMarker>();
		CircuitPortPick.BuildCards( part, markers );
		var layout = new CircuitPortCardLayout();
		var centre = CircuitWireDrawer.Center( part.GameObject );
		var view = Game.ActiveScene.Camera.WorldRotation;
		var height = (part.GameObject.Components.Get<ModelRenderer>()?.Model?.Bounds.Size.z ?? 50f)
			* MathF.Abs( part.GameObject.WorldScale.z ) * 0.5f;
		foreach ( var distance in new[] { 96f, 256f, 512f } )
		{
			var eye = centre - view.Forward * distance;
			layout.Place( markers, centre, height, eye, view.Up );
			foreach ( var card in markers )
			foreach ( var side in new[] { -0.48f, 0.48f } )
			{
				var corner = card.Position + layout.View.Right * (CircuitPortCardLayout.CellWidth * layout.Unit * side)
					+ layout.View.Up * (CircuitPortCardLayout.CellHeight * layout.Unit * side);
				tool.AimAtPorts( part, new Ray( eye, view.Forward ) );
				for ( var step = 1; step <= 16; step++ )
				{
					var point = centre + (corner - centre) * (step / 16f);
					tool.AimAtPorts( null, new Ray( eye, (point - eye).Normal ) );
					if ( !tool.Aimed.IsValid() ) break;
				}
				check.True( tool.Aimed == part && tool.AimedPort == card.Port, $"travel to {card.Port.Id} edge {side} at {distance}" );
			}
		}
		tool.Aim( default );
	}

	static void Flow( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return;

		var policy = CircuitPolicy.Current();
		var linkRate = policy.LinksPerSecond;
		var holder = new GameObject( player.GameObject, true, "circuit_test_wire_flow" );
		var tool = holder.AddComponent<CircuitWireTool>( false );
		tool.AutoOpen = true;
		var listener = rig.Object( "circuit_test_flow_listener" ).AddComponent<CircuitTestListener>();
		var scratch = new List<CircuitWireEnd>();
		try
		{
			CircuitLimits.Reset();
			policy.LinksPerSecond = 0;
			TraceBody( check, rig, player, tool );

			var a = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var b = rig.Spawn( "gate.negate", new Vector3( 0, 40, 600 ) );
			var b2 = rig.Spawn( "gate.negate", new Vector3( 0, 80, 600 ) );
			Travel( check, tool, b );
			var eye = a.WorldPosition - a.WorldRotation.Forward * 100;
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			check.True( tool.AimedPort == a.Ports.FindOutput( "Out" ), "a body click selects the unique output" );
			check.True( !tool.UnwireReady, "body fallback cannot unwire a port" );
			var top = a.WorldPosition + a.WorldRotation.Up * CircuitPortPick.RowLift;
			tool.AimAtPorts( null, new Ray( eye, (top - eye).Normal ) );
			check.True( tool.Aimed == a, "the part stays selected while moving off its body toward its ports" );
			tool.AimAtPorts( null, new Ray( eye, -a.WorldRotation.Forward ) );
			check.True( tool.Aimed is null && tool.AimedPort is null, "looking away clears the floating ports" );

			// Direct hits on bodies can start, cancel and restart a connection.
			check.Equal( 0, tool.WirePaint, "the default paint uses the accent" );
			tool.WirePaint = 5;
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			tool.PressPort( tool.Aimed, tool.AimedPort );
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			tool.PressPort( tool.Aimed, tool.AimedPort );
			check.True( !tool.Connecting && listener.Posted == 0, "second body click cancels without a link" );
			check.True( tool.PendingPart is null && tool.PendingPort is null, "cancel clears both pending endpoints" );
			check.Equal( 5, tool.WirePaint, "cancel keeps the selected colour" );
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			tool.PressPort( tool.Aimed, tool.AimedPort );
			check.True( tool.Connecting && tool.PendingPart == a && tool.PendingPort == a.Ports.FindOutput( "Out" ), "the first click starts a wire from that port" );
			check.True( b.WireInto( "A" ) is null, "and makes no wire yet" );
			check.True( !tool.PressPort( null, null ) && tool.PendingPart == a && listener.Posted == 0,
				"an empty selection leaves the endpoint pending and sends nothing" );
			check.True( tool.WouldConnect( b.Ports.FindInput( "A" ) ), "the input glows as a valid other end" );
			check.True( !tool.WouldConnect( a.Ports.FindOutput( "Out" ) ), "a same-direction port doesn't" );
			var secondEye = b.WorldPosition - b.WorldRotation.Forward * 100;
			tool.AimAtPorts( b, new Ray( secondEye, b.WorldRotation.Forward ) );
			check.True( tool.AimedPort == b.Ports.FindInput( "A" ), "body picks the only compatible destination" );
			check.True( tool.PressPort( tool.Aimed, tool.AimedPort ), "the second click makes the wire" );
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			check.True( tool.AimedPort == a.Ports.FindOutput( "Out" ) && !tool.UnwireReady, "wired body can be selected again without offering accidental deletion" );
			check.True( !tool.Connecting, "and the wire is no longer being made" );
			var wire = b.WireInto( "A" );
			check.True( wire is not null && wire.Source == a && string.Equals( wire.Output, "Out", StringComparison.Ordinal ) && wire.Format == 1, "output then input: the wire is data on the target" );
			check.Equal( 5, wire?.Route?.Paint ?? -1, "output-first link saves the selected paint" );
			check.True( tool.PendingPart is null && tool.PendingPort is null, "completion clears the pending selection" );
			check.Equal( 1, listener.Posted, "one made wire, one tool action" );

			// Input first: the same wire the other way round.
			tool.WirePaint = 8;
			tool.PressPort( b2, b2.Ports.FindInput( "A" ) );
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			check.True( tool.AimedPort == a.Ports.FindOutput( "Out" ), "input first finds the correct output again" );
			tool.PressPort( a, a.Ports.FindOutput( "Out" ) );
			var wire2 = b2.WireInto( "A" );
			check.True( wire2 is not null && wire2.Source == a && string.Equals( wire2.Output, "Out", StringComparison.Ordinal ), "input then output: the same wire" );
			check.Equal( 8, wire2?.Route?.Paint ?? -1, "input-first link saves its selected paint" );
			check.Equal( 5, wire?.Route?.Paint ?? -1, "a later colour does not change the earlier wire" );
			check.Equal( 2, listener.Posted, "two made wires, two tool actions" );

			tool.PressPort( b, b.Ports.FindOutput( "Out" ) );
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			check.True( tool.Aimed == a && tool.AimedPort is null, "two compatible inputs require a specific marker" );
			tool.CancelWire();

			// A second port whose kind doesn't fit is refused here, before anything is sent, and
			// the wire stays open for a valid other end (or for reload).
			var posted = listener.Posted;
			var text = rig.Spawn( "gate.string_upper" );
			var info = rig.Spawn( "sensor.object_info" );
			tool.PressPort( text, text.Ports.FindOutput( "Out" ) );
			check.True( tool.Connecting, "a string output can start a wire too" );
			check.True( !tool.WouldConnect( info.Ports.FindInput( "Object" ) ), "an object input doesn't glow for it" );
			check.True( !tool.PressPort( info, info.Ports.FindInput( "Object" ) ), "the mismatched second click is refused" );
			check.True( info.WireInto( "Object" ) is null, "nothing was wired" );
			check.Equal( posted, listener.Posted, "and nothing was sent to the host" );
			check.True( tool.Connecting, "the wire stays open" );
			tool.CancelWire();
			check.True( !tool.Connecting && listener.Posted == posted, "reload's cancel leaves nothing behind" );
			check.True( tool.PendingPart is null && tool.PendingPort is null, "reload clears the pending selection" );
			check.Equal( 8, tool.WirePaint, "reload keeps the selected paint" );

			// Clicking the starting port again cancels too, sending nothing.
			tool.PressPort( a, a.Ports.FindOutput( "Out" ) );
			tool.PressPort( a, a.Ports.FindOutput( "Out" ) );
			check.True( !tool.Connecting && listener.Posted == posted, "clicking the starting port again cancels" );

			// The ends: the host keeps both directions synced on the parts it touches.
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "a wire to read (replaces the first)" );
			check.Equal( $"in:A={a.GameObject.Id}/Out", b.WireEnds, "the target lists its incoming end" );
			check.True( (a.WireEnds ?? "").Contains( $"out:Out={b.GameObject.Id}/A" ), "the source lists its outgoing end" );
			check.True( CircuitWireEnds.Wired( b.WireEnds, "A" ) && !CircuitWireEnds.Wired( b.WireEnds, "B" ), "wired() reads either direction" );

			var incoming = new List<CircuitWireEnd>();
			CircuitWireEnds.Parse( b.WireEnds, true, incoming );
			check.Equal( 1, incoming.Count, "one incoming end parsed" );
			check.Equal( "A", incoming[0].Port, "its port" );
			check.Equal( a.GameObject.Id.ToString(), incoming[0].OtherId, "the other end's object" );
			check.Equal( "Out", incoming[0].OtherPort, "the other end's port" );
			check.True( incoming[0].Input, "it knows its direction" );

			var outgoing = new List<CircuitWireEnd>();
			CircuitWireEnds.Parse( a.WireEnds, false, outgoing );
			check.True( outgoing.Count >= 1, "the outgoing ends parse" );

			check.Equal( "A ← gate.add/Out", CircuitWireTool.Listing( b.WireEnds, "A", true, scratch ), "the listing names the other end's part and port" );
			var outListing = CircuitWireTool.Listing( a.WireEnds, "Out", false, scratch );
			check.True( outListing is not null && outListing.StartsWith( "Out → " ), "an output lists where it goes" );
			check.True( CircuitWireTool.Listing( "", "A", true, scratch ) is null, "no wires, no listing" );

			// The explicit bulk Unwire API still removes every destination of an output.
			var p = rig.Spawn( "gate.add", new Vector3( 0, 200, 600 ) );
			var q1 = rig.Spawn( "gate.negate", new Vector3( 0, 240, 600 ) );
			var q2 = rig.Spawn( "gate.add", new Vector3( 0, 280, 600 ) );
			var q3 = rig.Spawn( "gate.negate", new Vector3( 0, 320, 600 ) );
			var r = rig.Spawn( "gate.add", new Vector3( 0, 360, 600 ) );
			check.True( rig.Wire( p, "Out", q1, "A" ) is null, "wired q1" );
			check.True( rig.Wire( p, "Out", q2, "A" ) is null, "wired q2's A" );
			check.True( rig.Wire( p, "Out", q2, "B" ) is null, "and q2's B" );
			check.True( rig.Wire( r, "Out", q3, "A" ) is null, "q3 is fed by another output" );

			tool.Unwire( p, "Out" );
			check.True( q1.WireInto( "A" ) is null, "the output's wire into q1 is gone" );
			check.True( q2.WireInto( "A" ) is null && q2.WireInto( "B" ) is null, "and both of q2's" );
			check.True( q3.WireInto( "A" ) is not null && q3.WireInto( "A" ).Source == r, "another output's wire stays" );
			check.Equal( "", p.WireEnds, "the port shows no wires now" );

			check.True( rig.Wire( p, "Out", q1, "A" ) is null, "a wire to unwire by input" );
			tool.Unlink( q1, "A" );
			check.True( q1.WireInto( "A" ) is null, "right-clicking the input takes its wire off" );
			check.True( q3.WireInto( "A" ) is not null, "and leaves every other port alone" );

			// Unwiring counts against the wire rate, once for the whole port; a quiet port is
			// refused before it uses any.
			policy.LinksPerSecond = 1;
			tool.Link( p, "Out", q1, "A", 1 );
			check.True( q1.WireInto( "A" ) is not null, "a made wire spends the rate" );
			tool.Unwire( p, "Out" );
			check.True( q1.WireInto( "A" ) is not null, "with the rate spent the port keeps its wires" );
			tool.Unwire( p, "Else" );
			check.True( q1.WireInto( "A" ) is not null, "and a quiet port uses no wire to be refused" );
			policy.LinksPerSecond = 0;
			tool.Unwire( p, "Out" );
			check.True( q1.WireInto( "A" ) is null, "with the rate back, the port unwires" );
		}
		finally
		{
			policy.LinksPerSecond = linkRate;
			CircuitLimits.Reset();
			holder.DestroyImmediate();
			rig.Dispose();
		}
	}

	// Each step's hint exists and is a circuit. phrase, so the engine translates it.
	static void Hints( CircuitCheck check )
	{
		check.Equal( "#circuit.hint.wire_pick", CircuitWireTool.PickHint( false ), "the first step: click an output or an input" );
		check.Equal( "#circuit.hint.wire_other", CircuitWireTool.PickHint( true ), "the second: click the other end" );
		check.Equal( "#circuit.hint.wire_cancel", CircuitWireTool.CancelHint( true ), "reload cancels a wire being made" );
		check.True( CircuitWireTool.CancelHint( false ) is null, "no cancel hint with nothing being made" );
		check.Equal( "#circuit.hint.unwire_port", CircuitWireTool.UnwireHint( true ), "right-click to unwire over a wired port" );
		check.True( CircuitWireTool.UnwireHint( false ) is null, "no unwire hint over a quiet port" );

		check.True( CircuitWireTool.PickHint( false ).StartsWith( "#circuit." ) && CircuitWireTool.PickHint( true ).StartsWith( "#circuit." ), "the step hints are phrases" );
		check.True( CircuitWireTool.CancelHint( true ).StartsWith( "#circuit." ) && CircuitWireTool.UnwireHint( true ).StartsWith( "#circuit." ), "so is the rest" );
	}
}
