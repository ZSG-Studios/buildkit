public static class CircuitUnaryResetTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 )
			return "requires a disposable solo host";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var caller = Connection.Local;
		try
		{
			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			var negate = (CircuitNegateGate)rig.Spawn( "gate.negate" );
			var sink = (CircuitAddGate)rig.Spawn( "gate.add" );
			var sibling = (CircuitAddGate)rig.Spawn( "gate.add" );
			foreach ( var device in new CircuitComponent[] { source, negate, sink, sibling } )
				Ownable.Set( device.GameObject, caller );

			var incoming = Connect( source, source.Out, negate );
			var outgoing = Connect( negate, negate.Out, sink );
			var retained = Connect( source, source.Out, sibling );
			var incomingMate = incoming.Body;
			var outgoingMate = outgoing.Body;
			var retainedMate = retained.Body;
			var retainedRow = source.Out.Connections[1];

			source.Value = 7;
			rig.Run( 2, 0 );
			if ( negate.A != 7 || sink.A != -7 || sibling.A != 7 )
				return "initial native delivery must reach Negate, its sink and the sibling";

			check.Equal( null, CircuitNativeReset.Preflight( source, caller ), "preflight recognizes inbound Negate.A" );
			check.Equal( null, CircuitNativeReset.Preflight( sink, caller ), "preflight recognizes outbound Negate.Out" );
			check.Equal( null, CircuitNativeReset.Preflight( negate, caller ), "preflight recognizes both incident pairs" );
			var signature = CircuitNativeReset.Signature( negate );
			check.True( !string.IsNullOrEmpty( signature ), "preview binds both native pairs" );

			var outgoingEnd = outgoingMate.GetComponent<ManualLink>( true );
			outgoingEnd.SignalOutputId = "InvalidOut";
			check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Preflight( negate, caller ),
				"mismatched reciprocal stamp fails preflight" );
			check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Commit( negate, caller, signature ),
				"old approval cannot commit against a mismatched stamp" );
			check.True( PairLive( incoming, incomingMate ) && PairLive( outgoing, outgoingMate ) &&
				PairLive( retained, retainedMate ) && source.Out.Connections.Count == 2 &&
				source.Out.Connections[1] == retainedRow && negate.Out.Connections.Count == 1 &&
				negate.A == 7 && sink.A == -7 && sibling.A == 7, "refusal preserves all pairs, rows and live values" );

			outgoingEnd.SignalOutputId = "Out";
			check.Equal( null, CircuitNativeReset.Commit( negate, caller, CircuitNativeReset.Signature( negate ) ),
				"confirmed reset of Negate input and output" );
			check.True( !incoming.IsValid() && (!incomingMate.IsValid() || incomingMate.IsDestroyed) &&
				!outgoing.IsValid() && (!outgoingMate.IsValid() || outgoingMate.IsDestroyed),
				"only the four incident ends retire" );
			check.True( negate.Out.Connections.Count == 0 && negate.A == 0 && sink.A == 0 &&
				source.Out.Connections.Count == 1 && source.Out.Connections[0] == retainedRow &&
				PairLive( retained, retainedMate ) && sibling.A == 7, "reset clears both old paths and keeps the exact sibling" );

			source.Value = 13;
			rig.Run( 2, 0 );
			check.True( sibling.A == 13 && negate.A == 0 && sink.A == 0, "fresh value reaches only the sibling" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static ManualLink Connect( CircuitComponent source, SignalOutput output, CircuitComponent target )
	{
		var a = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( target.GameObject, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var end in new[] { a, b } )
		{
			end.SignalSource = source;
			end.SignalOutputId = "Out";
			end.SignalTarget = target;
			end.SignalInputId = "A";
		}
		output.Connections.Add( new SignalConnection { Target = target, Input = "A" } );
		return a;
	}

	static bool PairLive( ManualLink link, GameObject mate ) =>
		link.IsValid() && link.Active && mate.IsValid() && !mate.IsDestroyed && link.Body == mate &&
		mate.GetComponent<ManualLink>( true )?.Body == link.GameObject;
}
