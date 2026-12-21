/// <summary>Selectors release native-derived types after the final data link, without dropping control links.</summary>
public static class CircuitSelectorNativeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		try
		{
			CircuitLimits.Links().Clear();
			foreach ( var id in new[] { "gate.if", "gate.select" } )
			{
				Exercise( check, id, false );
				Exercise( check, id, true );
			}
		}
		finally { CircuitLimits.Links().Clear(); }
		return check.Result();
	}

	static void Exercise( CircuitCheck check, string id, bool retainOutput )
	{
		var rig = new CircuitTestRig();
		try
		{
			var gate = (CircuitSelector)rig.Spawn( id );
			var control = (CircuitConstant)rig.Spawn( "input.constant" );
			var data = (CircuitConstant)rig.Spawn( "input.constant" );
			var text = (CircuitConstant)rig.Spawn( "input.constant" );
			var isIf = id == "gate.if";
			var controlId = isIf ? "Condition" : "Index";
			var dataId = isIf ? "Then" : "A";
			var label = id + (retainOutput ? " output last" : " input last");
			var controlLink = Connect( control, control.Out, gate, controlId );
			control.Value = 1;
			control.Out.Emit( control, 1f );
			rig.Run( 4, 0.02f );
			check.True( Connected( controlLink, control.Out, gate, controlId ) &&
				gate.Input( controlId ).Number == 1 && Auto( gate, dataId ), label + " native control alone does not bind" );

			ManualLink outgoing = null;
			SignalOutput output = null;
			CircuitWeight sink = null;
			if ( retainOutput )
			{
				output = isIf ? ((CircuitIfGate)gate).Out : ((CircuitSelectGate)gate).Out;
				sink = (CircuitWeight)rig.Spawn( "physics.weight" );
				outgoing = Connect( gate, output, sink, "Mass" );
				rig.Run( 4, 0.02f );
				check.True( Connected( outgoing, output, sink, "Mass" ) && gate.Output( "Out" ).Number == 0 &&
					sink.Mass == 0 && NumberBound( gate ), label + " native output-first link binds before data arrives" );
			}

			var dataLink = Connect( data, data.Out, gate, dataId );
			rig.Run( 4, 0.02f );
			check.True( Connected( dataLink, data.Out, gate, dataId ) && data.Value == 0 &&
				gate.Input( dataId ).Number == 0 && gate.Output( "Out" ).Number == 0 && NumberBound( gate ),
				label + " steady-zero native input binds without an explicit emission" );
			data.Value = 27;
			data.Out.Emit( data, 27f );
			rig.Run( 4, 0.02f );
			check.True( NumberBound( gate ) && gate.Output( "Out" ).Number == 27,
				label + " real native data delivered while bound to Number" );
			if ( retainOutput )
				check.True( Connected( outgoing, output, sink, "Mass" ) && sink.Mass == 27,
					label + " normal forwarding delivers to the native consumer" );

			var signalEnds = gate.WireEnds;
			Disconnect( check, dataLink, data.Out, label + " native data" );
			rig.Run( 16, 0.02f );
			if ( retainOutput )
			{
				check.True( NumberBound( gate ) && Connected( outgoing, output, sink, "Mass" ),
					label + " the outgoing link alone retains Number" );
				Disconnect( check, outgoing, output, label + " native output" );
				rig.Run( 16, 0.02f );
			}

			check.True( Auto( gate, dataId ) && gate.Wires.Count == 0 && gate.WireEnds == signalEnds,
				label + " final native data disconnect returns to Auto on normal host ticks" );
			check.True( Connected( controlLink, control.Out, gate, controlId ) && gate.Input( controlId ).Number == 1,
				label + " exact native control pair and value survive" );
			text.Message = "ED text";
			check.Equal( null, rig.Wire( text, "Text", gate, dataId ), label + " accepts a fresh String wire" );
			rig.Run( 4, 0.02f );
			var bound = gate.Ports.FindOutput( "Out" );
			check.True( gate.WireInto( dataId )?.Source == text && bound.Type == CircuitType.String && !bound.Auto &&
				CircuitTestRig.Text( gate ) == "ED text", label + " new String binding delivers through the retained control" );
			check.True( Connected( controlLink, control.Out, gate, controlId ) && gate.Input( controlId ).Number == 1,
				label + " String bind preserves the native control" );
		}
		finally
		{
			rig.Dispose();
		}
	}

	static bool Auto( CircuitSelector gate, string input ) =>
		gate.Binding == 0 && gate.Ports.FindInput( input ).Auto && gate.Ports.FindOutput( "Out" ).Auto;

	static bool NumberBound( CircuitSelector gate ) =>
		gate.Binding == 1 + (int)CircuitType.Number && !gate.Ports.FindOutput( "Out" ).Auto &&
		gate.Ports.FindOutput( "Out" ).Type == CircuitType.Number;

	static ManualLink Connect( CircuitComponent source, SignalOutput output, CircuitComponent target, string input )
	{
		var first = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var second = new GameObject( target.GameObject, true, "link" ).AddComponent<ManualLink>();
		first.Body = second.GameObject;
		second.Body = first.GameObject;
		foreach ( var end in new[] { first, second } )
		{
			end.SignalSource = source;
			end.SignalOutputId = "Out";
			end.SignalTarget = target;
			end.SignalInputId = input;
		}
		output.Connections.Add( new SignalConnection { Target = target, Input = input } );
		return first;
	}

	static bool Connected( ManualLink first, SignalOutput output, CircuitComponent target, string input )
	{
		if ( !first.IsValid() || !first.Active || !first.Body.IsValid() || first.Body.IsDestroyed ) return false;
		var second = first.Body.GetComponent<ManualLink>( true );
		return second.IsValid() && second.Active && second.Body == first.GameObject &&
			first.SignalTarget == target && second.SignalTarget == target &&
			first.SignalInputId == input && second.SignalInputId == input &&
			output.Connections.Count == 1 && output.Connections[0].Target == target && output.Connections[0].Input == input;
	}

	static void Disconnect( CircuitCheck check, ManualLink first, SignalOutput output, string phase )
	{
		if ( !first.IsValid() ) { check.True( false, phase + " has a live carrier to remove" ); return; }
		var peer = first.Body;
		first.GameObject.DestroyImmediate();
		check.True( output.Connections.Count == 0 && (!peer.IsValid() || peer.IsDestroyed),
			phase + " disconnection removed the native row and queued its reciprocal carrier" );
		// The synchronous harness has no engine frame between Circuit ticks.
		if ( peer.IsValid() && peer.IsDestroyed ) peer.DestroyImmediate();
		check.True( !first.IsValid() && !peer.IsValid(), phase + " exact paired carriers are gone" );
	}
}
