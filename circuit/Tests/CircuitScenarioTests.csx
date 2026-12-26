/// <summary>Host scenario tests using injected player inputs on the control adapters.</summary>
public static class CircuitScenarioTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var hooks = CircuitHost.Hooks();
		var stand = new CircuitHostStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			Reverse( rig, check );
			Crane( rig, check );
			var go = rig.Keep( new GameObject( false, "prop99_static" ) );
			go.WorldPosition = new Vector3( 3072, -2048, 4096 );
			go.WorldRotation = Rotation.FromYaw( 37 );
			Ownable.Set( go, Connection.Local );
			var prop = go.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			prop.Tint = new Color( 0.42f, 0.63f, 0.85f, 0.6f );
			var box = go.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 12, 72, 84 );
			box.Center = new Vector3( 0, 24, 0 );
			var unused = go.AddComponent<BoxCollider>();
			unused.Enabled = false;
			go.Enabled = true;
			var model = go.GetComponent<ModelRenderer>( true );
			check.True( model.IsValid(), "prop has renderer" );
			if ( !model.IsValid() ) return check.Result();
			var original = model.Tint;
			var saved = prop.Tint;
			var door = go.AddComponent<CircuitFadingDoor>();
			door.CatalogId = "control.fading_door";
			check.True( prop.Tint == saved && model.Tint == original && !unused.Enabled, "attach leaves existing state intact" );
			door.Activation = CircuitDoorActivation.Timed;
			door.Seconds = 2;
			var pad = (CircuitKeypad)rig.Spawn( "input.keypad", go.WorldPosition + Vector3.Left * 95 );
			var user = Connection.Local;
			Ownable.Set( pad.GameObject, user );
			stand.PressRule = ( CircuitComponent part, Connection caller ) => part == pad && caller == user;
			var submit = CircuitKeypadHost.Hooks().Submit;
			check.True( rig.Wire( pad, "Grant", door, "Open" ) is null, "Grant wired to door" );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 12345 } );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 12346 } );
			rig.Run( 1, 0.02f );
			check.True( pad.Output( "Deny" ).IsOn && !door.IsOpen && !box.Tags.Has( "noclip" ), "denial keeps passage closed" );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 12345 } );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 12345 } );
			rig.Run( 1, 0.02f );
			check.True( pad.Output( "Grant" ).IsOn && door.IsOpen && box.Tags.Has( "noclip" ), "grant releases barrier" );
			pad.RunThink( 0.6f );
			rig.Run( 1, 0.02f );
			check.True( !pad.Output( "Grant" ).IsOn && door.IsOpen, "timed hold after pulse" );
			door.RunThink( 2.1f );
			check.True( !box.Tags.Has( "noclip" ) && !door.IsOpen && door.IsWired( "Open" ), "door closes wired" );
		}
		finally
		{
			stand.PressRule = null;
			hooks.Host = stand.Next;
			rig.Dispose();
		}
		return check.Result();
	}

	static void Reverse( CircuitTestRig rig, CircuitCheck check )
	{
		var at = new Vector3( 5500, -2200, 4300 );
		var seat = (CircuitPodController)rig.Spawn( "input.pod", at );
		var driver = rig.Object( "circuit_scenario_driver", at );
		var rear = (CircuitFeedCamera)rig.Spawn( "display.camera", at - Vector3.Forward * 60 );
		var screen = (CircuitMonitor)rig.Spawn( "display.monitor", at + Vector3.Forward * 30 );
		foreach ( var obj in new[] { seat.GameObject, rear.GameObject, screen.GameObject } ) Ownable.Set( obj, Connection.Local );
		rear.WorldRotation = Rotation.FromYaw( 180 );
		rear.RunEvaluate();
		var invert = rig.Spawn( "gate.not" );
		check.True( rig.Wire( seat, "Backward", invert, "A" ) is null && rig.Wire( invert, "Out", screen, "Off" ) is null && rig.Wire( rear, "Camera", screen, "Camera" ) is null, "reverse and feed connected" );
		seat.Drive( driver, ( string action ) => action == "Backward", Angles.Zero );
		rig.Run( 1, 0.02f );
		check.True( screen.ViewFor( Connection.Local ) == rear, "reversing enables the rear screen" );
		check.Near( -Vector3.Forward, rear.View().Rotation.Forward, 0.01f, "faces rear" );
		seat.Drive( null, null, Angles.Zero );
		rig.Run( 1, 0.02f );
		check.True( screen.ViewFor( Connection.Local ) is null && rear.Broadcasting, "seat exit turns the screen off" );
	}

	static void Crane( CircuitTestRig rig, CircuitCheck check )
	{
		var at = new Vector3( 5600, -2000, 4300 );
		var stand = rig.Object( "circuit_scenario_base", at );
		stand.AddComponent<Rigidbody>().MotionEnabled = false;
		var boom = new GameObject( stand, true, "boom" ).AddComponent<LengthConstraintEntity>( false );
		var winch = new GameObject( stand, true, "winch" ).AddComponent<LengthConstraintEntity>( false );
		boom.MinLength = winch.MinLength = 0;
		boom.MaxLength = winch.MaxLength = 100;
		var a = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic", at );
		var b = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic", at );
		foreach ( var unit in new[] { a, b } )
		{
			unit.GameObject.AddComponent<FixedJoint>( false ).Body = stand;
			unit.RunEvaluate();
		}
		check.True( a.Toggle( boom ) && b.Toggle( winch ), "two independent mechanisms selected" );
		var raise = (CircuitConstant)rig.Spawn( "input.constant" );
		var lower = (CircuitConstant)rig.Spawn( "input.constant" );
		raise.Value = 20;
		lower.Value = 75;
		check.True( rig.Wire( raise, "Out", a, "Length" ) is null && rig.Wire( lower, "Out", b, "Length" ) is null, "independent controls" );
		rig.Run( 1, 0.02f );
		check.True( boom.Length == 0.2f && winch.Length == 0.75f, "two independent commands" );
		raise.Value = 50;
		rig.Run( 1, 0.02f );
		check.True( boom.Length == 0.5f && winch.Length == 0.75f, "boom leaves winch fixed" );
		lower.Value = 110;
		rig.Run( 1, 0.02f );
		check.True( boom.Length == 0.5f && winch.Length == 1f, "winch clamps without moving boom" );
	}
}
