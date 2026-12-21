public static class CircuitPodActivationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var pod = (CircuitPodController)rig.Spawn( "input.pod" );
			check.Equal( "VACANT", pod.FieldText, "first host activation before any control tick" );
			check.True( !pod.Output( "Driving" ).IsOn && !pod.Output( "Driver" ).Entity.IsValid() &&
				pod.Output( "Aim" ).Angle == Angles.Zero, "new seat is idle" );

			var driver = rig.Object( "pod_activation_driver" );
			var aim = new Angles( 12, 34, 0 );
			pod.Drive( driver, ( string action ) => action == "Forward" || action == "attack1", aim );
			check.Equal( "DRIVING", pod.FieldText, "active seat" );
			pod.Enabled = false;
			pod.Enabled = true;
			check.True( pod.Active && pod.FieldText == "DRIVING" && pod.Output( "Driving" ).IsOn &&
				pod.Output( "Driver" ).Entity == driver && pod.Output( "Aim" ).Angle == aim,
				"reactivation preserves driver, reading and aim" );
			foreach ( var key in CircuitPodController.Keys )
				check.True( pod.Output( key ).IsOn == (key == "Forward" || key == "Attack1"), "retained " + key );

			pod.Drive( null, null, Angles.Zero );
			check.Equal( "VACANT", pod.FieldText, "exit restores vacant face" );
			check.True( !pod.Output( "Driving" ).IsOn && !pod.Output( "Driver" ).Entity.IsValid() &&
				pod.Output( "Aim" ).Angle == Angles.Zero, "exit clears driver and aim" );
			foreach ( var key in CircuitPodController.Keys )
				check.True( !pod.Output( key ).IsOn, "cleared " + key );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
