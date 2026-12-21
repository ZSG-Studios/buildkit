/// <summary>Reset complete stamped pairs, including sparse slots on both expandable
/// gate families. Check the exact retained row, both carriers and subsequent delivery.</summary>
public static class CircuitNativeExpandedTests
{
	static ManualLink Pair( CircuitComponent source, SignalOutput port, CircuitComponent target, string input )
	{
		var a = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( target.GameObject, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var link in new[] { a, b } )
		{
			link.SignalSource = source;
			link.SignalOutputId = "Out";
			link.SignalTarget = target;
			link.SignalInputId = input;
		}
		port.Connections.Add( new SignalConnection { Target = target, Input = input } );
		return a;
	}

	static bool Kept( SignalOutput output, SignalConnection row, ManualLink link, GameObject partner )
	{
		return output.Connections.Count == 1 && output.Connections[0] == row && link.IsValid() && link.Active &&
			link.Body == partner && partner.IsValid() && !partner.IsDestroyed &&
			partner.GetComponent<ManualLink>( true )?.Body == link.GameObject;
	}

	static void Sparse( CircuitCheck check, CircuitTestRig rig, bool logic, string[] ids )
	{
		// Start this case on a normal tick before native rows exist, so EmitNative cannot replay them.
		rig.Run( 1, 0.02f );
		var source = rig.Spawn( logic ? "gate.not" : "input.constant" );
		var output = logic ? ((CircuitNotGate)source).Out : ((CircuitConstant)source).Out;
		var target = (CircuitMultiGate)rig.Spawn( logic ? "gate.and" : "gate.add" );
		var sibling = rig.Spawn( logic ? "gate.or" : "gate.multiply" );
		var label = target.CatalogId + " " + string.Join( ",", ids );
		var removed = new List<ManualLink>();
		var partners = new List<GameObject>();
		foreach ( var id in ids )
		{
			var carrier = Pair( source, output, target, id );
			removed.Add( carrier );
			partners.Add( carrier.Body );
		}
		var keep = Pair( source, output, sibling, ids[0] );
		var keepBody = keep.Body;
		var row = output.Connections[ids.Length];
		if ( logic ) output.Emit( source, true );
		else ((CircuitConstant)source).Value = 7;
		foreach ( var id in ids )
			check.True( target.Input( id )?.IsOn == true, label + " initial " + id );
		var slots = target.Slots;
		var signature = CircuitNativeReset.Signature( target );
		check.Equal( null, CircuitNativeReset.Commit( target, Connection.Local, signature ), label + " commit" );
		check.True( Kept( output, row, keep, keepBody ) && sibling.Input( ids[0] )?.IsOn == true,
			label + " exact sibling survives" );
		for ( int i = 0; i < ids.Length; i++ )
		{
			check.True( !removed[i].IsValid() && (!partners[i].IsValid() || partners[i].IsDestroyed),
				label + " paired retirement " + ids[i] );
			check.True( target.Input( ids[i] )?.IsOn == false, label + " synchronous reset " + ids[i] );
		}
		if ( logic ) output.Emit( source, false );
		else ((CircuitConstant)source).Value = 0;
		check.True( sibling.Input( ids[0] )?.IsOn == false, label + " sibling low" );
		if ( logic ) output.Emit( source, true );
		else ((CircuitConstant)source).Value = 11;
		check.True( sibling.Input( ids[0] )?.IsOn == true && target.Slots == slots, label + " sibling high, slots stable" );
		foreach ( var id in ids )
			check.True( target.Input( id )?.IsOn == false, label + " no redelivery " + id );
	}

	static void ConstantSource( CircuitCheck check, CircuitTestRig rig )
	{
		// Start this case on a normal tick before native rows exist, so EmitNative cannot replay them.
		rig.Run( 1, 0.02f );
		var first = (CircuitConstant)rig.Spawn( "input.constant" );
		var second = (CircuitConstant)rig.Spawn( "input.constant" );
		var target = (CircuitAddGate)rig.Spawn( "gate.add" );
		var selected = Pair( first, first.Out, target, "H" );
		var keep = Pair( second, second.Out, target, "C" );
		var partner = keep.Body;
		var row = second.Out.Connections[0];
		first.Value = 13;
		second.Value = 19;
		check.True( target.H == 13 && target.C == 19, "independent constants" );
		check.Equal( null, CircuitNativeReset.Commit( first, Connection.Local, CircuitNativeReset.Signature( first ) ),
			"constant source reset" );
		check.True( !selected.IsValid() && first.Out.Connections.Count == 0 && target.H == 0 && target.C == 19 &&
			Kept( second.Out, row, keep, partner ), "same receiver retains unrelated constant" );
		first.Value = 27;
		second.Value = 33;
		check.True( target.H == 0 && target.C == 33, "only the surviving constant delivers" );
	}

	static void Refused( CircuitCheck check, CircuitTestRig rig, string entry, string input, string output )
	{
		var source = (CircuitConstant)rig.Spawn( "input.constant" );
		var target = rig.Spawn( entry );
		var link = Pair( source, source.Out, target, input );
		var partner = link.Body;
		var row = source.Out.Connections[0];
		link.SignalOutputId = output;
		partner.GetComponent<ManualLink>( true ).SignalOutputId = output;
		check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Commit( source, Connection.Local, "invalid" ),
			entry + " rejects " + output + "/" + input );
		check.True( Kept( source.Out, row, link, partner ), "refusal preserves pair and row" );
	}

	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 ) return "requires disposable solo host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			foreach ( var logic in new[] { false, true } )
			{
				Sparse( check, rig, logic, new[] { "C", "E", "G" } );
				Sparse( check, rig, logic, new[] { "D", "F", "H" } );
			}
			ConstantSource( check, rig );
			Refused( check, rig, "gate.subtract", "C", "Out" );
			Refused( check, rig, "gate.xor", "H", "Out" );
			Refused( check, rig, "gate.add", "I", "Out" );
			Refused( check, rig, "gate.add", "CC", "Out" );
			Refused( check, rig, "gate.add", "C", "Text" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
