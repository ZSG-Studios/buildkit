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
		Hints( check );
		return check.Result();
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
		var listener = rig.Object( "circuit_test_flow_listener" ).AddComponent<CircuitTestListener>();
		var scratch = new List<CircuitWireEnd>();
		try
		{
			CircuitLimits.Reset();
			policy.LinksPerSecond = 0;

			var a = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var b = rig.Spawn( "gate.negate", new Vector3( 0, 40, 600 ) );
			var b2 = rig.Spawn( "gate.negate", new Vector3( 0, 80, 600 ) );
			var eye = a.WorldPosition - a.WorldRotation.Forward * 100;
			tool.AimAtPorts( a, new Ray( eye, a.WorldRotation.Forward ) );
			var top = a.WorldPosition + a.WorldRotation.Up * CircuitPortPick.RowLift;
			tool.AimAtPorts( null, new Ray( eye, (top - eye).Normal ) );
			check.True( tool.Aimed == a, "the part stays selected while moving off its body toward its ports" );
			tool.AimAtPorts( null, new Ray( eye, -a.WorldRotation.Forward ) );
			check.True( tool.Aimed is null && tool.AimedPort is null, "looking away clears the floating ports" );

			// Output first: click the output, then the input — done.
			tool.PressPort( a, a.Ports.FindOutput( "Out" ) );
			check.True( tool.Connecting && tool.PendingPart == a && tool.PendingPort == a.Ports.FindOutput( "Out" ), "the first click starts a wire from that port" );
			check.True( b.WireInto( "A" ) is null, "and makes no wire yet" );
			check.True( tool.WouldConnect( b.Ports.FindInput( "A" ) ), "the input glows as a valid other end" );
			check.True( !tool.WouldConnect( a.Ports.FindOutput( "Out" ) ), "a same-direction port doesn't" );
			check.True( tool.PressPort( b, b.Ports.FindInput( "A" ) ), "the second click makes the wire" );
			check.True( !tool.Connecting, "and the wire is no longer being made" );
			var wire = b.WireInto( "A" );
			check.True( wire is not null && wire.Source == a && string.Equals( wire.Output, "Out", StringComparison.Ordinal ) && wire.Format == 1, "output then input: the wire is data on the target" );
			check.Equal( 1, listener.Posted, "one made wire, one tool action" );

			// Input first: the same wire the other way round.
			tool.PressPort( b2, b2.Ports.FindInput( "A" ) );
			tool.PressPort( a, a.Ports.FindOutput( "Out" ) );
			var wire2 = b2.WireInto( "A" );
			check.True( wire2 is not null && wire2.Source == a && string.Equals( wire2.Output, "Out", StringComparison.Ordinal ), "input then output: the same wire" );
			check.Equal( 2, listener.Posted, "two made wires, two tool actions" );

			// A second port whose kind doesn't fit is refused here, before anything is sent, and
			// the wire stays open for a valid other end (or for reload).
			var posted = listener.Posted;
			var text = rig.Spawn( "gate.string_upper" );
			var num = rig.Spawn( "gate.negate" );
			tool.PressPort( text, text.Ports.FindOutput( "Out" ) );
			check.True( tool.Connecting, "a string output can start a wire too" );
			check.True( !tool.WouldConnect( num.Ports.FindInput( "A" ) ), "a number input doesn't glow for it" );
			check.True( !tool.PressPort( num, num.Ports.FindInput( "A" ) ), "the mismatched second click is refused" );
			check.True( num.WireInto( "A" ) is null, "nothing was wired" );
			check.Equal( posted, listener.Posted, "and nothing was sent to the host" );
			check.True( tool.Connecting, "the wire stays open" );
			tool.CancelWire();
			check.True( !tool.Connecting && listener.Posted == posted, "reload's cancel leaves nothing behind" );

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

			// Right-click unwires one port: an output takes every wire it fed off, an input its
			// own — and no others.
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
