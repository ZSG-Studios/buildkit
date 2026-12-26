/// <summary>A stock Sandbox link into If next to Circuit wires, and a target that goes away.</summary>
public static class CircuitSelectionLifecycleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var from = (CircuitConstant)rig.Spawn( "input.constant" );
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

			from.Message = "shut";
			rig.Run( 1, 0 );
			check.Equal( null, rig.Wire( from, "Text", gate, "Else" ), "a text wire beside a Sandbox link" );
			gate.Then = 3;
			rig.Run( 2, 0 );
			check.Equal( "shut", gate.Output( "Out" ).Text, "Else while off" );
			rig.Feed( gate, "Condition", true );
			check.Equal( 3.0, CircuitTestRig.Number( gate ), "the Sandbox number while on" );
			CircuitWiring.Unlink( Connection.Local, gate, "Else" );
			check.Equal( 3.0, gate.Input( "Then" ).Number, "removing the wire leaves the Sandbox value" );

			var screen = rig.Spawn( "display.monitor" );
			check.Equal( null, rig.Wire( gate, "Out", screen, "Camera" ), "an output wire to a camera input" );
			screen.GameObject.DestroyImmediate();
			rig.Run( 2, 0 );
			check.Equal( 0, gate.Wires.Count, "a destroyed target leaves no wire on the gate" );
			var next = rig.Spawn( "display.text_screen" );
			check.Equal( null, rig.Wire( gate, "Out", next, "Text" ), "and the output wires again" );
			rig.Run( 2, 0 );
			check.Equal( "3", next.Input( "Text" ).Text, "and sends" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
