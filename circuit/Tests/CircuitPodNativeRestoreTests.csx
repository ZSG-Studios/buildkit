public static class CircuitPodNativeRestoreTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var pod = (CircuitPodController)rig.Spawn( "input.pod" );
		try
		{
			var driver = rig.Object( "pod_driver" );
			Ownable.Set( pod.GameObject, Connection.Local );
			var lamp = rig.Object( "pod_light" );
			var light = lamp.AddComponent<PointLightEntity>();
			var a = new GameObject( pod.GameObject, true, "link" ).AddComponent<ManualLink>();
			var b = new GameObject( lamp, true, "link" ).AddComponent<ManualLink>();
			a.Body = b.GameObject;
			b.Body = a.GameObject;
			foreach ( var link in new[] { a, b } )
			{
				link.SignalSource = pod;
				link.SignalTarget = light;
				link.SignalOutputId = "Driving";
				link.SignalInputId = "On";
			}
			var output = pod.Driving;
			var row = new SignalConnection { Target = light, Input = "On" };
			output.Connections.Add( row );
			var external = rig.Object( "outside_seat" ).AddComponent<ButtonEntity>();
			external.Enabled = false;
			var second = new SignalConnection { Target = light, Input = "On" };
			pod.Drive( driver, key => false, Angles.Zero );
			check.True( light.On, "native connection live" );
			pod.BeforeSave( "seat" );
			pod.Drive( null, null, Angles.Zero );
			light.On = true; // Simulate the native saved property overlay.
			pod.AfterLoad( "seat" );
			check.True( !light.On && output == pod.Driving && output.Connections.Single() == row, "sole direct light released" );
			light.On = true;
			pod.AfterLoad( "seat" );
			check.True( light.On, "receipt consumed" );

			for ( var i = 0; i < 4; i++ )
			{
				pod.Drive( driver, key => false, Angles.Zero );
				if ( i == 0 ) external.Pressed.Connections.Add( second );
				pod.BeforeSave( "seat" );
				external.Pressed.Connections.Clear();
				pod.Drive( null, null, Angles.Zero );
				if ( i == 1 ) external.Pressed.Connections.Add( second );
				if ( i == 2 ) b.Enabled = false;
				if ( i == 3 ) pod.BeforeSave( "low" );
				light.On = true;
				pod.AfterLoad( "seat" );
				check.True( light.On, "unsafe or superseded release " + i );
				external.Pressed.Connections.Clear();
				b.Enabled = true;
			}
		}
		finally
		{
			Global.SetSaveData( "circuit.pod.v1." + pod.Id + ".Driving", "" );
			rig.Dispose();
		}
		return check.Result();
	}
}
