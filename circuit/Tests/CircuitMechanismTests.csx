public static class CircuitMechanismTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var at = new Vector3( 2800, 2100, 3200 );
			var unit = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic", at );
			var stand = rig.Object( "stand", at );
			stand.AddComponent<Rigidbody>().MotionEnabled = false;
			var weld = unit.GameObject.AddComponent<FixedJoint>( false );
			weld.Body = stand;
			var a = new GameObject( stand, true, "boom" ).AddComponent<LengthConstraintEntity>( false );
			var b = new GameObject( stand, true, "winch" ).AddComponent<LengthConstraintEntity>( false );
			b.GameObject.WorldPosition = at + Vector3.Up * 20;
			a.MinLength = b.MinLength = 10;
			a.MaxLength = 110;
			b.MaxLength = 210;
			a.Length = b.Length = 0.3f;
			unit.RunEvaluate();
			check.True( unit.Selected && unit.Linked.Count == 0 && a.Length == 0.3f && b.Length == 0.3f, "ambiguous welded base idle" );
			check.True( CircuitMechanism.Pick( unit, stand, b.WorldPosition ) == b, "pick nearest winch" );
			check.True( unit.Toggle( a ) && unit.Toggle( b ), "link hydraulic pair" );
			unit.Length = 160;
			unit.RunEvaluate();
			check.True( a.Length == 1 && b.Length == 0.75f, "separate stops" );
			b.GameObject.Tags.Add( "player" );
			unit.RunThink( 0.21f );
			check.True( unit.Linked.Count == 1 && unit.Output( "Count" ).Number == 1, "protected target revoked" );
			b.GameObject.Tags.Remove( "player" );
			unit.Length = 10;
			unit.RunEvaluate();
			check.True( a.Length == 0 && b.Length == 0.75f, "access return needs relink" );

			var servo = (CircuitServo)rig.Spawn( "physics.servo", at );
			var first = Arm( rig, stand, at );
			var second = Arm( rig, stand, at + Vector3.Up * 50 );
			first.LimitEnabled = true;
			first.MinAngle = -5;
			first.MaxAngle = 5;
			first.MaxTorque = 321;
			servo.Torque = 200000;
			servo.Speed = 400;
			check.True( servo.Toggle( first ) && servo.Toggle( second ), "select two arms" );
			var dial = (CircuitConstant)rig.Spawn( "input.constant", at );
			dial.Value = 60;
			dial.RunEvaluate();
			check.True( rig.Wire( dial, "Out", servo, "Angle" ) is null, "wire servo" );
			servo.RunThink( 0.1f );
			check.True( first.TargetAngle == 5 && second.TargetAngle <= 36.01f && second.TargetAngle > 5 && first.MaxTorque == 100000, "joint stop and host caps" );
			check.True( servo.Output( "Count" ).Number == 2 && !servo.Output( "Reached" ).IsOn, "group waits for actual angles" );
			check.Near( first.Angle, (float)servo.Output( "AngleNow" ).Number, 0.01f, "measured feedback" );
			dial.Value = 0;
			dial.RunEvaluate();
			CircuitSystem.Step( 0.1f );
			servo.RunThink( 0.1f );
			check.True( servo.Output( "Reached" ).IsOn, "both arms at zero complete" );
			first.GameObject.Tags.Add( "player" );
			servo.RunThink( 0.1f );
			check.True( servo.Targets.Count == 1 && first.Motor == HingeJoint.MotorMode.Disabled && first.MaxTorque == 321, "release and restore motor on revocation" );
			second.GameObject.DestroyImmediate();
			servo.RunThink( 0.1f );
			check.True( servo.Output( "Count" ).Number == 0 && !servo.Output( "Reached" ).IsOn, "deleted arm cannot complete" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static HingeJoint Arm( CircuitTestRig rig, GameObject stand, Vector3 at )
	{
		var arm = rig.Object( "arm", at );
		arm.AddComponent<Rigidbody>();
		var joint = arm.AddComponent<HingeJoint>();
		joint.Body = stand;
		joint.Motor = HingeJoint.MotorMode.Disabled;
		joint.LimitEnabled = false;
		return joint;
	}
}
