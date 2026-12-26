/// <summary>
/// Making and removing wires on the host: values flow at once and down chains, every refusal,
/// replacing a wire, unwiring resets the input, and each wire is data on its target (format 1,
/// no object carries it) while two roots get at most one tagged, sentinel-stamped group pair
/// between them — never one pair or a beam per wire.
/// </summary>
public static class CircuitWiringTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var a = rig.Spawn( "gate.add", new Vector3( 0, 0, 0 ) );
			var b = rig.Spawn( "gate.add", new Vector3( 0, 50, 0 ) );
			var c = rig.Spawn( "gate.negate", new Vector3( 0, 100, 0 ) );

			rig.Feed( a, "A", 2.0 );
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "number to number wires" );
			check.Equal( 2.0, b.Input( "A" ).Number, "the current value arrives when wired" );
			check.Equal( 2.0, CircuitTestRig.Number( b ), "and the target evaluates" );

			check.True( rig.Wire( b, "Out", c, "A" ) is null, "chain wires" );
			rig.Feed( a, "B", 3.0 );
			check.Equal( 5.0, CircuitTestRig.Number( b ), "a change travels down the wire" );
			check.Equal( -5.0, CircuitTestRig.Number( c ), "and down the chain in the same tick" );

			var wire = c.WireInto( "a" );
			check.True( wire is not null, "the wire is found by input, ignoring case" );
			check.True( wire.Source == b && wire.Output == "Out" && wire.Input == "A", "the wire records both ends" );
			check.True( wire.IsLive, "a fresh wire is live" );
			check.Equal( 1, wire.Format, "a new wire is format 1: data, no object carries it" );
			check.True( wire.Link is null, "a data wire keeps no link of its own" );

			// The roots' group pair: one pair under both roots (not per wire), tagged and stamped.
			var targetPair = PairBetween( c, b );
			check.True( targetPair.IsValid(), "the group pair sits under the target's root" );
			var sourcePair = targetPair?.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			check.True( sourcePair.IsValid() && sourcePair.Root == b.GameObject.Root, "its other end sits under the source's root" );
			check.True( sourcePair?.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body == targetPair, "the two ends point at each other" );
			check.True( CircuitGrouping.IsStamped( targetPair?.Components.Get<ManualLink>( FindMode.EverythingInSelf ) ), "the pair is sentinel-stamped" );
			check.True( targetPair?.Components.Get<LineRenderer>( FindMode.EverythingInSelf ) is null, "no beam on the pair: the client drawer draws wires" );

			// A second wire between roots that already have their pair adds nothing.
			var bPairsBefore = PairCount( b );
			check.True( rig.Wire( a, "Out", b, "B" ) is null, "a second wire between the same roots" );
			check.Equal( bPairsBefore, PairCount( b ), "the existing pair carries it: nothing new under the roots" );

			// Refusals.
			var text = rig.Spawn( "gate.string_upper" );
			var not = rig.Spawn( "gate.not" );
			var screen = rig.Spawn( "display.monitor" );
			check.Equal( "circuit.refuse.needs_object", rig.Wire( text, "Out", screen, "Camera" ), "text can't name an object, and the refusal says what fits" );
			check.True( screen.Wires.Count == 0, "a refused wire leaves nothing" );
			check.Equal( "circuit.refuse.no_port", rig.Wire( a, "Nope", c, "A" ), "unknown output" );
			check.Equal( "circuit.refuse.no_port", rig.Wire( a, "Out", c, "Nope" ), "unknown input" );
			check.Equal( "circuit.refuse.no_port", rig.Wire( a, "A", c, "A" ), "an input isn't an output" );
			check.Equal( "circuit.refuse.no_target", rig.Wire( null, "Out", c, "A" ), "missing source" );
			check.Equal( "circuit.refuse.no_target", rig.Wire( a, "Out", null, "A" ), "missing target" );
			var refused = CircuitWiring.Link( new CircuitLinkRequest { Caller = null, Source = a, Output = "Out", Target = not, Input = "A" } );
			check.Equal( "circuit.refuse.unavailable", refused.Reason, "no caller, no wire" );
			check.True( !refused.Ok && refused.Object is null, "a refusal makes nothing" );

			// Number and Bool convert across a wire.
			check.True( rig.Wire( a, "Out", not, "A" ) is null, "number feeds bool" );
			check.True( !CircuitTestRig.Bool( not ), "5 counts as on, so NOT is off" );
			var toNumber = rig.Spawn( "gate.add" );
			check.True( rig.Wire( not, "Out", toNumber, "A" ) is null, "bool feeds number" );
			check.Equal( 0.0, CircuitTestRig.Number( toNumber ), "off arrives as 0" );
			rig.Feed( a, "A", -3.0 );
			check.Equal( 1.0, CircuitTestRig.Number( toNumber ), "on arrives as 1" );

			// Replacing a wire into the same input: the data goes, the pairs stay put.
			check.True( rig.Wire( a, "Out", c, "A" ) is null, "rewiring an input replaces its wire" );
			check.Equal( 1, c.Wires.Count, "still one wire into it" );
			check.True( PairBetween( a, c ).IsValid() && PairBetween( b, c ).IsValid(), "both pairs are untouched by a rewire (the release hasn't run yet)" );
			check.Equal( 0.0, CircuitTestRig.Number( c ), "the new source's value arrives (A = -3 + 3)" );

			// Unwiring: the wire data goes, and the pairs into c — whose last wires went — are
			// released a step later. The a-b pair stays: the second a→b wire is still live.
			rig.Feed( a, "B", 10.0 );
			check.Equal( -7.0, CircuitTestRig.Number( c ), "wired value before unwiring" );
			check.True( CircuitWiring.Unlink( Connection.Local, c, "A" ) is null, "unwire" );
			check.True( c.WireInto( "A" ) is null && c.Wires.Count == 0, "the wire is gone" );
			check.Equal( 0.0, c.Input( "A" ).Number, "the input goes back to its unwired value" );
			check.Equal( 0.0, CircuitTestRig.Number( c ), "and the component re-evaluates" );
			rig.Run( 2, 0 );
			check.True( !PairBetween( b, c ).IsValid(), "the b-c pair is released once no live wire is left" );
			check.True( !PairBetween( a, c ).IsValid(), "so is the a-c pair" );
			check.True( PairBetween( a, b ).IsValid(), "the pair for the wire that remains stays" );
			check.Equal( "circuit.refuse.no_wire", CircuitWiring.Unlink( Connection.Local, c, "A" ), "nothing left to unwire" );
			check.Equal( "circuit.refuse.no_target", CircuitWiring.Unlink( Connection.Local, null, "A" ), "unwire needs a target" );
			check.Equal( "circuit.refuse.unavailable", CircuitWiring.Unlink( null, b, "A" ), "unwire needs a caller" );
			check.True( b.WireInto( "A" ) is not null, "a refused unwire leaves the wire" );

			rig.Feed( a, "B", 20.0 );
			check.Equal( 0.0, CircuitTestRig.Number( c ), "an unwired input no longer follows its old source" );

			// A wire within one root (both gates under one object) makes no pair at all.
			var inside = rig.Spawn( "gate.add" );
			var insideTwo = rig.Spawn( "gate.negate" );
			inside.GameObject.SetParent( insideTwo.GameObject );
			check.True( rig.Wire( inside, "Out", insideTwo, "A" ) is null, "a same-root wire" );
			check.True( PairCount( insideTwo ) == 0, "no pair for a same-root wire" );
			check.True( insideTwo.WireInto( "A" ).IsLive, "and the wire is live with no link at all" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	// The tagged group pair under target's root whose partner is under source's root. One destroyed
	// this frame still reads as valid, so IsDestroyed is checked too.
	static GameObject PairBetween( CircuitComponent target, CircuitComponent source )
	{
		foreach ( var child in target.GameObject.Root.Children )
		{
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( CircuitGrouping.Tag ) ) continue;
			var body = child.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			if ( body.IsValid() && !body.IsDestroyed && body.Root == source.GameObject.Root ) return child;
		}

		return null;
	}

	// How many live tagged pair objects sit under the component's root.
	static int PairCount( CircuitComponent component )
	{
		var count = 0;
		foreach ( var child in component.GameObject.Root.Children )
		{
			if ( child.IsValid() && !child.IsDestroyed && child.Tags.Has( CircuitGrouping.Tag ) ) count++;
		}

		return count;
	}
}
