public static class CircuitPodRestoreTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = (CircuitPodController)rig.Spawn( "input.pod" );
			var driver = rig.Object( "pod_restore_driver" );
			var aim = new Angles( 15, 35, 0 );
			source.Drive( driver, action => true, aim );
			var savedText = source.FieldText;
			if ( savedText != "DRIVING" || !CircuitTestRig.Bool( source, "Driving" ) )
				return "source seat never reached the occupied state";
			source.Drive( null, null, Angles.Zero );

			var restored = (CircuitPodController)rig.Spawn( "input.pod" );
			var sink = rig.Spawn( "gate.or" );
			if ( rig.Wire( restored, "Driving", sink, "A" ) is not null ) return "Driving sink link refused";
			CircuitSystem.Step( 0 );
			check.Equal( "VACANT", restored.FieldText, "first activation before sync replay" );
			VacantOutputs( check, restored, sink, "fresh" );

			// Overlay only the presentation value after activation, as in the restore receipt.
			restored.FieldText = savedText;
			VacantOutputs( check, restored, sink, "overlay" );
			AfterLoad( restored );
			AfterLoad( restored ); // Repeating the notification must leave controls unchanged.
			CircuitSystem.Step( 0 );
			check.Equal( "VACANT", restored.FieldText, "post-activation overlay corrected without a control tick" );
			VacantOutputs( check, restored, sink, "restored" );

			restored.Drive( driver, action => action == "Forward" || action == "attack1", aim );
			CircuitSystem.Step( 0 );
			check.True( CircuitTestRig.Bool( sink ) && restored.FieldText == "DRIVING", "wired sink responds to a genuine driver" );
			restored.FieldText = "VACANT";
			AfterLoad( restored );
			AfterLoad( restored ); // Repeating the notification must leave controls unchanged.
			CircuitSystem.Step( 0 );
			check.Equal( "DRIVING", restored.FieldText, "callback uses occupied state over stale label" );
			check.True( CircuitTestRig.Bool( restored, "Driving" ) && sink.IsWired( "A" ) && CircuitTestRig.Bool( sink ) &&
				restored.Output( "Aim" ).Angle == aim && restored.Output( "Driver" ).Entity == driver,
				"occupied callback preserves driver, aim and live sink" );
			foreach ( var key in CircuitPodController.Keys )
				check.True( CircuitTestRig.Bool( restored, key ) == (key == "Forward" || key == "Attack1"),
					"occupied callback preserves " + key );

			restored.Drive( null, null, Angles.Zero );
			CircuitSystem.Step( 0 );
			check.Equal( "VACANT", restored.FieldText, "driver exit republishes the vacant face" );
			VacantOutputs( check, restored, sink, "exit" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void AfterLoad( Component component )
	{
		// Use the actual callback if the component implements it. Baseline must
		// still reach the state assertion, with no scene-wide callback broadcast.
		if ( component is Global.ISaveEvents listener )
			listener.AfterLoad( "circuit-pod-restore-test" );
	}

	static void VacantOutputs( CircuitCheck check, CircuitPodController pod, CircuitComponent sink, string phase )
	{
		check.True( !CircuitTestRig.Bool( pod, "Driving" ) && !pod.Output( "Driver" ).Entity.IsValid() &&
			pod.Output( "Aim" ).Angle == Angles.Zero, phase + " driving, driver and aim clear" );
		check.True( sink.IsWired( "A" ) && !CircuitTestRig.Bool( sink ), phase + " linked Driving sink remains off" );
		foreach ( var key in CircuitPodController.Keys )
			check.True( !CircuitTestRig.Bool( pod, key ), phase + " clears " + key );
	}
}
