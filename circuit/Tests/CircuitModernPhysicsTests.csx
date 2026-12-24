public static class CircuitModernPhysicsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var unit = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic" );
			var a = new GameObject( unit.GameObject, true, "boom" ).AddComponent<LengthConstraintEntity>( false );
			var b = new GameObject( unit.GameObject, true, "winch" ).AddComponent<LengthConstraintEntity>( false );
			a.MinLength = b.MinLength = 0;
			a.MaxLength = 100;
			b.MaxLength = 200;
			b.Length = 0;
			unit.Length = 50;
			unit.RunEvaluate();
			check.True( unit.Targets().Count == 0, "ambiguous setup is idle" );
			check.True( unit.Toggle( a ) && a.Length == 0.5f && b.Length == 0, "drive boom independently" );
			check.True( unit.Toggle( b ) && b.Length == 0.25f, "linked pair uses individual ranges" );
			unit.Toggle( a );
			unit.Length = 100;
			unit.RunEvaluate();
			check.True( a.Length == 0.5f && b.Length == 0.5f, "drive winch independently" );
			b.GameObject.DestroyImmediate();
			check.True( unit.Targets().Count == 0, "no auto reassignment after deletion" );

			var at = new Vector3( 1800, 1500, 3500 );
			var servo = (CircuitServo)rig.Spawn( "physics.servo", at );
			var baseObject = rig.Object( "stand", at );
			baseObject.AddComponent<Rigidbody>().MotionEnabled = false;
			var arm = rig.Object( "arm", at );
			arm.AddComponent<Rigidbody>();
			var hinge = arm.AddComponent<HingeJoint>();
			hinge.Body = baseObject;
			hinge.Motor = HingeJoint.MotorMode.Disabled;
			check.True( servo.Toggle( hinge ), "select hinge" );
			check.True( hinge.Motor == HingeJoint.MotorMode.Disabled, "idle without wire" );
			var dial = (CircuitConstant)rig.Spawn( "input.constant", at );
			dial.Value = 60;
			dial.RunEvaluate();
			check.True( rig.Wire( dial, "Out", servo, "Angle" ) is null, "angle connected" );
			servo.RunThink( 0.1f );
			check.True( hinge.Motor == HingeJoint.MotorMode.TargetAngle && hinge.TargetAngle > 0 && hinge.TargetAngle <= 9.01f, "limited movement" );
			dial.Value = -30;
			CircuitSystem.Step( 0.1f );
			servo.RunThink( 0.1f );
			check.True( hinge.TargetAngle < 9, "reverse angle" );
			servo.Toggle( hinge );
			check.True( hinge.Motor == HingeJoint.MotorMode.Disabled, "release on unlink" );

			var ball = (CircuitHoverball)rig.Spawn( "physics.hoverball", at + Vector3.Up * 150 );
			check.True( ball.Describe().StartsWith( "Wire On to hover" ), "an unwired hoverball says what it waits for" );
			rig.Feed( ball, "On", 1.0 );
			check.True( !ball.Describe().StartsWith( "Wire On" ), "the hint goes once On is wired" );

			var origin = at + Vector3.Up * 300;
			var magnet = (CircuitMagnet)rig.Spawn( "physics.magnet", origin );
			Ownable.Set( magnet.GameObject, Connection.Local );
			for ( int i = 1; i <= 3; i++ )
			{
				var prop = rig.Object( "load", origin + Vector3.Forward * 15 * i );
				prop.AddComponent<BoxCollider>().Scale = Vector3.One * 4;
				prop.AddComponent<Rigidbody>();
			}
			rig.Feed( magnet, "On", 1.0 );
			magnet.RunThink( 0.02f );
			check.True( magnet.Output( "Count" ).Number == 1, "single pickup" );
			rig.Feed( magnet, "On", 0.0 );
			magnet.RunThink( 0.02f );
			check.True( !magnet.Output( "Holding" ).IsOn, "drop on power loss" );
			magnet.Multiple = true;
			magnet.Limit = 2;
			rig.Feed( magnet, "On", 1.0 );
			magnet.RunThink( 0.02f );
			check.True( magnet.Output( "Count" ).Number == 2, "group pickup capped" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
