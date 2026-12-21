/// <summary>Exercise native numbered slots rather than Circuit's named data wires.</summary>
public static class CircuitNativeChipTests
{
	static ManualLink Connect( Component source, SignalOutput port, string output, Component target, string input )
	{
		var a = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( target.GameObject, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var end in new[] { a, b } )
		{
			end.SignalSource = source;
			end.SignalOutputId = output;
			end.SignalTarget = target;
			end.SignalInputId = input;
		}
		port.Connections.Add( new SignalConnection { Target = target, Input = input } );
		return a;
	}

	static string Send( CircuitChipTool tool, CircuitChipComponent chip, string packed )
	{
		tool.Part( 0, 1, packed );
		tool.Upload( new ToolMode.SelectionPoint { GameObject = chip.GameObject, LocalTransform = new Transform() } );
		return tool.Refusal;
	}

	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || !player.IsValid() || Connection.All.Count() != 1 ) return "requires a disposable solo host";
		var rig = new CircuitChipTestRig();
		var check = new CircuitCheck();
		var holder = new GameObject( player.GameObject, true, "circuit_test_native_chip_tool" );
		try
		{
			var tool = holder.AddComponent<CircuitChipTool>( false );
			var original = "@inputs A B\n@outputs X Y\nX = A * 2\nY = B * 3";
			var reordered = "@inputs B A\n@outputs Y X\nX = A * 2\nY = B * 3";
			var packed = new CircuitChipBundle { Source = reordered }.Pack();
			var chip = rig.Chip( original, new Vector3( 750, 1100, 5200 ) );
			var left = (CircuitAddGate)rig.Circuit.Spawn( "gate.add" );
			var right = (CircuitAddGate)rig.Circuit.Spawn( "gate.add" );
			var sink = (CircuitAddGate)rig.Circuit.Spawn( "gate.add" );
			var sibling = (CircuitAddGate)rig.Circuit.Spawn( "gate.add" );
			var one = Connect( left, left.Out, "Out", chip, "In1" );
			var two = Connect( right, right.Out, "Out", chip, "In2" );
			var first = Connect( chip, chip.Out1, "Out1", sink, "A" );
			var keep = Connect( left, left.Out, "Out", sibling, "A" );
			left.A = 3;
			right.A = 7;
			rig.Run( 2 );
			check.True( chip.In1 == 3 && chip.In2 == 7 && sink.A == 6 && sibling.A == 3, "old numbered mapping" );
			var oldSpec = chip.PortSpec;
			var oldMachine = CircuitChipSystem.Machine( chip );
			CircuitChipUploads.Compiles().Clear();
			check.Equal( "circuit.refuse.chip_layout", Send( tool, chip, packed ), "initial reorder review" );
			// The local harness uses request id zero, as in CircuitChipToolTests.
			tool.DismissLayout( 0 );
			check.Equal( "circuit.refuse.chip_layout", Send( tool, chip, packed ), "cancel requires another review" );
			check.True( chip.PortSpec == oldSpec && chip.Source == original && CircuitChipSystem.Machine( chip ) == oldMachine &&
				one.Active && two.Active && first.Active && keep.Active, "cancel preserves machine and carriers" );

			var previous = CircuitNativeReset.Signature( chip );
			var second = Connect( chip, chip.Out2, "Out2", sink, "B" );
			rig.Run( 1 );
			check.True( sink.A == 6 && sink.B == 21, "two independent old outputs" );
			check.Equal( "circuit.refuse.confirm_change", CircuitNativeReset.Commit( chip, Connection.Local, previous ),
				"new numbered carrier invalidates the preview" );
			check.True( one.Active && two.Active && first.Active && second.Active && keep.Active &&
				chip.PortSpec == oldSpec && CircuitChipSystem.Machine( chip ) == oldMachine, "stale approval removes nothing" );
			tool.DismissLayout( 0 );
			check.Equal( "circuit.refuse.chip_layout", Send( tool, chip, packed ), "fresh review of all four carriers" );
			check.Equal( null, Send( tool, chip, packed ), "confirmed reorder" );
			check.True( chip.Source == reordered && chip.PortSpec != oldSpec && chip.Ports.Inputs[0].Id == "B" &&
				chip.Ports.Outputs[0].Id == "Y", "both declarations reversed" );
			check.True( chip.Out1.Connections.Count == 0 && chip.Out2.Connections.Count == 0 &&
				right.Out.Connections.Count == 0 && left.Out.Connections.Count == 1 &&
				left.Out.Connections[0].Target == sibling && keep.Active && keep.Body.IsValid(), "only sibling survives" );
			check.True( sink.A == 0 && sink.B == 0, "both old receivers reset synchronously" );
			left.A = 13;
			right.A = 17;
			rig.Run( 2 );
			check.True( chip.In1 == 0 && chip.In2 == 0 && sibling.A == 13, "old sources reach only the sibling" );
			chip.In1 = 5;
			chip.In2 = 11;
			rig.Run( 2 );
			check.True( CircuitTestRig.Number( chip, "Y" ) == 15 && CircuitTestRig.Number( chip, "X" ) == 22 &&
				sink.A == 0 && sink.B == 0, "new slots work without stale delivery" );
		}
		finally
		{
			CircuitChipUploads.Compiles().Clear();
			holder.DestroyImmediate();
			rig.Dispose();
		}
		return check.Result();
	}
}
