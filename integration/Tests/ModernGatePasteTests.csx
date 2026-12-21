/// <summary>Duplicate and reload an AND interlock and two string-bound selectors.</summary>
public static class ModernGatePasteTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -3 );
		try
		{
			var source = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Zero, "modern_gate_source" );
			var gate = (CircuitAndGate)rig.Circuit( "gate.and", Vector3.Forward * 96f, "modern_interlock" );
			var branch = (CircuitSelector)rig.Circuit( "gate.if", Vector3.Left * 96f, "modern_branch" );
			var select = (CircuitSelector)rig.Circuit( "gate.select", Vector3.Right * 96f, "modern_select" );
			source.Value = 1;
			source.Message = "interlock";
			CircuitSystem.Step( 0 );
			foreach ( var id in new[] { "A", "B", "C" } )
				check.Equal( null, rig.Wire( source, "Out", gate, id ), "activate " + id );
			CircuitSystem.Step( 0 );
			check.True( gate.Output( "Out" ).IsOn, "all three inputs on" );
			check.Equal( null, CircuitWiring.Unlink( rig.Caller, gate, "C" ), "disconnect C" );
			check.Equal( null, rig.Wire( source, "Out", branch, "Condition" ), "If control" );
			check.Equal( null, rig.Wire( source, "Out", select, "Index" ), "Select control" );
			check.True( branch.Binding == 0 && select.Binding == 0, "control wires leave both selectors unbound" );
			check.Equal( null, rig.Wire( source, "Text", branch, "Then" ), "If data" );
			check.Equal( null, rig.Wire( source, "Text", select, "A" ), "Select data" );
			CircuitSystem.Step( 0 );
			check.True( Locked( gate, source ) && Bound( branch, source, "Condition", "Then" ) &&
				Bound( select, source, "Index", "A" ), "original disconnected C and string bindings" );
			var text = rig.CopyArea( Vector3.Zero, 320f, false );
			check.True( text is not null && rig.LastCount == 4, "copy gate assembly " + rig.LastReason );
			if ( text is null || rig.LastCount != 4 ) return check.Result();
			Inspect( check, rig, source, gate, 480f, "duplicate" );
			var upload = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			check.Equal( null, upload, "reload the original saved data" );
			if ( upload is null ) Inspect( check, rig, source, gate, 960f, "reload" );
			check.True( Locked( gate, source ) && Bound( branch, source, "Condition", "Then" ) &&
				Bound( select, source, "Index", "A" ), "edits on copies leave the original unchanged" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static bool Locked( CircuitAndGate gate, CircuitConstant source )
	{
		return gate.Slots == 7 && gate.CanForget( "C" ) && !gate.CanForget( "D" ) &&
			gate.Ports.FindInput( "D" ) is not null && gate.WireInto( "C" ) is null &&
			gate.WireInto( "A" )?.Source == source && gate.WireInto( "B" )?.Source == source &&
			gate.Input( "A" ).IsOn && gate.Input( "B" ).IsOn && !gate.Input( "C" ).IsOn && !gate.Output( "Out" ).IsOn;
	}

	static bool Bound( CircuitSelector selector, CircuitConstant source, string control, string input )
	{
		return selector.Binding == 1 + (int)CircuitType.String && selector.WireInto( control )?.Source == source &&
			selector.WireInto( input )?.Source == source && selector.WireInto( input )?.Output == "Text" &&
			selector.Ports.FindInput( input ).Type == CircuitType.String &&
			selector.Ports.FindOutput( "Out" ).Type == CircuitType.String && selector.Output( "Out" ).Text == "interlock";
	}

	static void Inspect( BuildkitCheck check, BuildkitRig rig, CircuitConstant original, CircuitAndGate interlock,
		float height, string label )
	{
		var roots = rig.Paste( Vector3.Up * height );
		rig.Track( roots );
		CircuitSystem.Step( 0 );
		var source = BuildkitRig.CircuitOn( roots, "modern_gate_source" ) as CircuitConstant;
		var gate = BuildkitRig.CircuitOn( roots, "modern_interlock" ) as CircuitAndGate;
		var branch = BuildkitRig.CircuitOn( roots, "modern_branch" ) as CircuitSelector;
		var select = BuildkitRig.CircuitOn( roots, "modern_select" ) as CircuitSelector;
		var valid = roots.Count == 4 && source.IsValid() && gate.IsValid() && branch.IsValid() && select.IsValid() &&
			source != original && gate != interlock;
		check.True( valid, label + " restores independent roots " + rig.LastReason );
		if ( !valid ) return;
		check.True( Locked( gate, source ), label + " disconnected C remains active, D is spare" );
		check.True( Bound( branch, source, "Condition", "Then" ) && Bound( select, source, "Index", "A" ),
			label + " restores typed selector data and controls" );
		var a = gate.WireInto( "A" );
		var b = gate.WireInto( "B" );
		check.True( gate.Forget( "C" ), label + " explicitly remove C" );
		CircuitSystem.Step( 0 );
		check.True( gate.Slots == 3 && gate.Output( "Out" ).IsOn && gate.WireInto( "A" ) == a &&
			gate.WireInto( "B" ) == b && gate.Ports.FindInput( "D" ) is null, label + " unlock without rewiring" );
		check.Equal( null, CircuitWiring.Unlink( rig.Caller, select, "A" ), label + " disconnect last Select data" );
		check.True( select.Binding == 0 && select.WireInto( "Index" )?.Source == source &&
			Bound( branch, source, "Condition", "Then" ), label + " only Select clears inference" );
	}
}
