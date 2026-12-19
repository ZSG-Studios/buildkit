/// <summary>
/// The input components' host logic: button presses and toggling, constants, numpad keys and
/// numpad outputs over the channel bus, the pod controller's keys and the camera controller's view.
/// </summary>
public static class CircuitInputComponentTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Button( check, rig );
			Constant( check, rig );
			Numpad( check, rig );
			Pod( check, rig );
			Camera( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Button( CircuitCheck check, CircuitTestRig rig )
	{
		var button = (CircuitButton)rig.Spawn( "input.button" );
		button.OnValue = 5;
		button.OffValue = -1;
		CircuitSystem.Step( 0 );
		check.Equal( -1.0, CircuitTestRig.Number( button ), "a button starts at its off value" );

		button.Push( true );
		CircuitSystem.Step( 0 );
		check.Equal( 5.0, CircuitTestRig.Number( button ), "held: on value" );
		button.Push( false );
		CircuitSystem.Step( 0 );
		check.Equal( -1.0, CircuitTestRig.Number( button ), "released: off value" );

		button.Toggle = true;
		button.Push( true );
		button.Push( false );
		CircuitSystem.Step( 0 );
		check.True( button.IsOn && CircuitTestRig.Number( button ) == 5, "a toggle stays on after release" );
		button.Push( true );
		CircuitSystem.Step( 0 );
		check.True( !button.IsOn, "and the next press turns it off" );
		check.True( !button.Pressing( default ), "a toggle doesn't hold the press" );

		button.OnValue = float.NaN;
		check.True( float.IsFinite( button.OnValue ), "a non-finite value is refused" );
	}

	static void Constant( CircuitCheck check, CircuitTestRig rig )
	{
		var constant = (CircuitConstant)rig.Spawn( "input.constant" );
		constant.Value = 42;
		constant.Message = "hello";
		CircuitSystem.Step( 0 );
		check.Equal( 42.0, CircuitTestRig.Number( constant ), "a constant outputs its value" );
		check.Equal( "hello", CircuitTestRig.Text( constant, "Text" ), "and its text" );
	}

	static void Numpad( CircuitCheck check, CircuitTestRig rig )
	{
		var key = (CircuitNumpadInput)rig.Spawn( "input.numpad" );
		key.Pad = 7;
		key.OnValue = 3;
		var pad = (CircuitNumpadOutput)rig.Spawn( "input.numpad_output" );
		pad.Pad = 7;
		var other = (CircuitNumpadOutput)rig.Spawn( "input.numpad_output" );
		other.Pad = 2;
		rig.Run( 1, 0.1f );

		key.PressKey( true );
		CircuitSystem.Step( 0 );
		check.Equal( 3.0, CircuitTestRig.Number( key ), "a held key outputs its value" );
		key.PressKey( false );
		CircuitSystem.Step( 0 );
		check.Equal( 0.0, CircuitTestRig.Number( key ), "and 0 when released" );

		rig.Feed( pad, "On", true );
		CircuitSystem.Step( 0 );
		check.True( key.IsOn, "a numpad output on the same key presses it over the bus" );
		rig.Feed( other, "On", true );
		rig.Feed( pad, "On", false );
		CircuitSystem.Step( 0 );
		check.True( !key.IsOn, "another key's output doesn't" );

		rig.Feed( pad, "On", true );
		check.True( key.IsOn, "pressed again" );
		pad.GameObject.Enabled = false;
		CircuitSystem.Step( 0 );
		check.True( !key.IsOn, "a numpad output going away lets its key go" );
		pad.GameObject.Enabled = true;
		rig.Feed( pad, "On", false );

		key.Toggle = true;
		key.PressKey( true );
		key.PressKey( false );
		check.True( key.IsOn, "a toggling key latches" );
		key.PressKey( true );
		check.True( !key.IsOn, "and unlatches on the next press" );

		key.Pad = 42;
		check.Equal( 9, key.Pad, "the key is clamped to 0-9" );
	}

	static void Pod( CircuitCheck check, CircuitTestRig rig )
	{
		var pod = (CircuitPodController)rig.Spawn( "input.pod" );
		var driver = rig.Object( "circuit_test_driver" );
		pod.Drive( driver, ( string action ) => action == "Forward" || action == "attack1", new Angles( 10, 20, 0 ) );
		CircuitSystem.Step( 0 );
		check.True( CircuitTestRig.Bool( pod, "Driving" ), "driving while someone drives" );
		check.True( CircuitTestRig.Bool( pod, "Forward" ) && CircuitTestRig.Bool( pod, "Attack1" ), "held keys are on" );
		check.True( !CircuitTestRig.Bool( pod, "Backward" ) && !CircuitTestRig.Bool( pod, "Use" ), "others are off" );
		check.Equal( 20f, pod.Output( "Aim" ).Angle.yaw, "aim is the driver's view" );
		check.True( pod.Output( "Driver" ).Entity == driver, "driver is the player" );

		pod.Drive( null, null, Angles.Zero );
		check.True( !CircuitTestRig.Bool( pod, "Driving" ) && !CircuitTestRig.Bool( pod, "Forward" ), "nobody driving: everything off" );
		check.True( pod.Output( "Driver" ).Entity is null, "and no driver" );
	}

	static void Camera( CircuitCheck check, CircuitTestRig rig )
	{
		var camera = (CircuitCameraController)rig.Spawn( "input.camera", new Vector3( 100, 0, 0 ) );
		camera.See( Connection.Local );
		check.True( camera.Viewer == Guid.Empty, "no view while Activate is off" );

		rig.Feed( camera, "Activate", true );
		camera.See( Connection.Local );
		check.True( camera.Viewer == Connection.Local.Id, "the player sees through it while Activate is on" );
		check.True( CircuitTestRig.Bool( camera, "Viewing" ), "Viewing is on" );

		rig.Feed( camera, "Position", new Vector3( 0, 0, 50 ) );
		camera.Relative = true;
		check.Near( new Vector3( 100, 0, 50 ), camera.View().Position, 0.01f, "Position is relative to the controller" );
		camera.Relative = false;
		check.Near( new Vector3( 0, 0, 50 ), camera.View().Position, 0.01f, "or in the world" );

		rig.Feed( camera, "Position", new Vector3( 1000000, 0, 0 ) );
		var max = CircuitHost.Limits().MaxCameraDistance;
		check.Near( max, camera.View().Position.Distance( camera.WorldPosition ), 0.1f, "the view stays within MaxCameraDistance" );
		rig.Feed( camera, "Position", new Vector3( float.NaN, 0, 0 ) );
		check.True( CircuitPlacement.IsFinite( camera.View().Position ) && camera.View().Position.Distance( camera.WorldPosition ) <= max + 0.1f, "a non-finite position still gives a real view in range" );

		rig.Feed( camera, "Angle", new Angles( 0, 90, 0 ) );
		check.Near( 90f, camera.View().Rotation.Angles().yaw, 0.1f, "Angle turns the view" );

		camera.Fov = 500;
		check.Equal( 150f, camera.Fov, "the field of view is clamped" );
		camera.Fov = -3;
		check.Equal( 0f, camera.Fov, "0 or less keeps the player's" );

		rig.Feed( camera, "Activate", false );
		check.True( camera.Viewer == Guid.Empty && !CircuitTestRig.Bool( camera, "Viewing" ), "turning Activate off ends the view" );
	}
}
