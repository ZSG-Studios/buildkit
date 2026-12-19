/// <summary>
/// Making and removing wires on the host: values flow at once and down chains, every refusal,
/// replacing a wire, unwiring resets the input, and each wire is a ManualLink pair with a beam.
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

			// Link objects: a ManualLink pair under both roots, a beam on the target side.
			var targetLink = wire.Link;
			var targetManual = targetLink.Components.Get<ManualLink>();
			check.True( targetManual is not null, "target side has a ManualLink" );
			check.True( targetLink.Parent == c.GameObject.Root, "target link sits under the target's root" );
			var sourceLink = targetManual?.Body;
			check.True( sourceLink.IsValid() && sourceLink.Parent == b.GameObject.Root, "source link sits under the source's root" );
			check.True( sourceLink?.Components.Get<ManualLink>()?.Body == targetLink, "the ManualLinks point at each other" );
			var beam = targetLink.Components.Get<CircuitWireBeam>();
			check.True( beam is not null && beam.From == b.GameObject && beam.To == c.GameObject, "the beam runs source to target" );

			// Refusals.
			var text = rig.Spawn( "gate.string_upper" );
			var not = rig.Spawn( "gate.not" );
			check.Equal( "circuit.refuse.type_mismatch", rig.Wire( text, "Out", c, "A" ), "string can't feed a number" );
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

			// Replacing a wire into the same input.
			var oldLink = c.WireInto( "A" ).Link;
			check.True( rig.Wire( a, "Out", c, "A" ) is null, "rewiring an input replaces its wire" );
			check.Equal( 1, c.Wires.Count, "still one wire into it" );
			check.True( !oldLink.IsValid() || oldLink.IsDestroyed, "the old link is removed" );
			check.Equal( 0.0, CircuitTestRig.Number( c ), "the new source's value arrives (A = -3 + 3)" );

			// Unwiring.
			rig.Feed( a, "B", 10.0 );
			check.Equal( -7.0, CircuitTestRig.Number( c ), "wired value before unwiring" );
			var link = c.WireInto( "A" ).Link;
			check.True( CircuitWiring.Unlink( Connection.Local, c, "A" ) is null, "unwire" );
			check.True( c.WireInto( "A" ) is null && c.Wires.Count == 0, "the wire is gone" );
			check.True( !link.IsValid() || link.IsDestroyed, "its link is removed" );
			check.Equal( 0.0, c.Input( "A" ).Number, "the input goes back to its unwired value" );
			check.Equal( 0.0, CircuitTestRig.Number( c ), "and the component re-evaluates" );
			check.Equal( "circuit.refuse.no_wire", CircuitWiring.Unlink( Connection.Local, c, "A" ), "nothing left to unwire" );
			check.Equal( "circuit.refuse.no_target", CircuitWiring.Unlink( Connection.Local, null, "A" ), "unwire needs a target" );
			check.Equal( "circuit.refuse.unavailable", CircuitWiring.Unlink( null, b, "A" ), "unwire needs a caller" );
			check.True( b.WireInto( "A" ) is not null, "a refused unwire leaves the wire" );

			rig.Feed( a, "B", 20.0 );
			check.Equal( 0.0, CircuitTestRig.Number( c ), "an unwired input no longer follows its old source" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
