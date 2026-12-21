/// <summary>Native signal stamps and Circuit data edges share one selector binding.</summary>
public static class CircuitSelectionLifecycleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var from = rig.Spawn( "input.constant" );
			var gate = (CircuitIfGate)rig.Spawn( "gate.if" );
			var a = rig.Keep( new GameObject( from.GameObject, true, "link" ) );
			var b = rig.Keep( new GameObject( gate.GameObject, true, "link" ) );
			var stamp = a.AddComponent<ManualLink>();
			stamp.Body = b;
			b.AddComponent<ManualLink>().Body = a;
			stamp.SignalSource = from;
			stamp.SignalOutputId = "Out";
			stamp.SignalTarget = gate;
			stamp.SignalInputId = "Then";
			check.True( gate.HasNativeData(), "stamp on the partner counts as native data" );
			check.Equal( "circuit.refuse.type_mismatch", rig.Wire( from, "Text", gate, "Else" ), "incompatible native destination refuses before bind" );
			check.True( gate.Binding == 0 && gate.Wires.Count == 0, "failed admission has no side effects" );
			gate.Then = 0;
			check.True( rig.Wire( from, "Out", gate, "Else" ) is null, "compatible data alongside native" );
			CircuitWiring.Unlink( Connection.Local, gate, "Else" );
			check.True( !gate.Ports.FindOutput( "Out" ).Auto, "native data retains type" );
			stamp.SignalInputId = "Condition";
			CircuitWiring.ResetSelection( gate );
			check.True( gate.Binding == 0 && !gate.HasNativeData(), "control stamp alone cannot retain binding" );

			var screen = rig.Spawn( "display.monitor" );
			check.True( rig.Wire( gate, "Out", screen, "Camera" ) is null && gate.Output( "Out" ).Type == CircuitType.Entity,
				"concrete output destination after native disconnect" );
			screen.GameObject.Destroy();
			CircuitWiring.ResetSelection( gate );
			check.True( gate.Binding == 0, "pending-destroy destination does not retain a stale type" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
