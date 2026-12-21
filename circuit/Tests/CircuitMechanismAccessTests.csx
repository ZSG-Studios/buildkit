public static class CircuitMechanismAccessTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var at = new Vector3( 3600, -1800, 4500 );
			Hydraulic( check, rig, at );
			Servo( check, rig, at + Vector3.Up * 100 );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static GameObject Body( CircuitTestRig rig, string name, Vector3 position, bool movable )
	{
		var go = rig.Object( name, position );
		go.AddComponent<BoxCollider>().Scale = Vector3.One * 4;
		go.AddComponent<Rigidbody>().MotionEnabled = movable;
		return go;
	}

	static void Hydraulic( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var control = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic", at );
		var stand = Body( rig, "ram base", at, false );
		var load = Body( rig, "ram load", at + Vector3.Forward * 20, true );
		var pin = new GameObject( stand, true, "ram pin" );
		var tip = new GameObject( load, true, "ram end" );
		var joint = pin.AddComponent<SliderJoint>();
		joint.Body = tip;
		joint.MinLength = 20;
		joint.MaxLength = 20;
		var item = pin.AddComponent<LengthConstraintEntity>();
		item.Joint = joint;
		item.MinLength = 10;
		item.MaxLength = 50;
		item.Length = 0.25f;
		item.Animated = true;
		check.True( !control.Toggle( item ) && CircuitMechanism.Pick( control, stand, at ) is null, "stock animation excluded from pick and toggle" );
		item.Animated = false;
		check.True( control.Toggle( item ) && item.Length == 0.25f, "passive slider idle until driven" );
		control.Length = 40;
		control.RunEvaluate();
		check.Equal( 0.75f, item.Length, "permitted slider driven" );
		item.Animated = true;
		control.RunThink( 0.21f );
		check.True( control.Linked.Count == 0 && control.Output( "Count" ).Number == 0, "animation takeover revokes selection" );
		item.Length = 0.5f;
		control.Length = 50;
		control.RunEvaluate();
		check.Equal( 0.5f, item.Length, "no write through animation" );
		item.Animated = false;
		check.True( control.Toggle( item ) && item.Length == 1, "explicit reselection" );
		Ownable.Set( load, Connection.Local );
		check.True( CircuitPhysics.MayTouch( control, pin ) && !CircuitPhysics.MayTouch( control, tip ), "only remote end is protected" );
		control.Length = 10;
		control.RunEvaluate();
		check.True( item.Length == 1 && control.Linked.Count == 0 && !control.Toggle( item ), "revalidate before writing to protected far end" );
		check.True( CircuitMechanism.Pick( control, stand, at ) is null, "protected slider not highlighted" );
		Ownable.Set( control.GameObject, Connection.Local );
		control.RunThink( 0.21f );
		check.True( control.Linked.Count == 0 && item.Length == 1, "restoring access does not auto-relink" );
		check.True( control.Toggle( item ) && item.Length == 0, "authorized pair can relink" );
		joint.Body = null;
		control.RunThink( 0.21f );
		check.True( control.Linked.Count == 0 && !control.Eligible( item ), "lost endpoint drops slider" );
	}

	static void Servo( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var control = (CircuitServo)rig.Spawn( "physics.servo", at );
		var stand = Body( rig, "hinge base", at, false );
		var arm = Body( rig, "hinge arm", at + Vector3.Left * 10, true );
		var pin = new GameObject( stand, true, "hinge end" );
		var joint = arm.AddComponent<HingeJoint>();
		joint.Body = pin;
		joint.Motor = HingeJoint.MotorMode.Disabled;
		joint.MaxTorque = 456;
		var source = (CircuitConstant)rig.Spawn( "input.constant", at );
		source.Value = 20;
		source.RunEvaluate();
		check.True( rig.Wire( source, "Out", control, "Angle" ) is null && control.Toggle( joint ), "select passive hinge" );
		control.RunThink( 0.1f );
		check.True( joint.Motor == HingeJoint.MotorMode.TargetAngle, "servo engaged" );
		Ownable.Set( stand, Connection.Local );
		control.RunThink( 0.1f );
		check.True( control.Targets.Count == 0 && joint.Motor == HingeJoint.MotorMode.Disabled && joint.MaxTorque == 456, "far-end revocation restores passive hinge" );
		check.True( !control.Toggle( joint ) && CircuitMechanism.Pick( control, arm, at ) is null, "protected hinge unavailable" );
		Ownable.Set( control.GameObject, Connection.Local );
		check.True( control.Toggle( joint ), "authorized hinge relink" );
		var motor = arm.AddComponent<MotorEntity>( false );
		motor.Joint = joint;
		motor.StartActive = false;
		motor.Enabled = true;
		motor.ForwardSignal( 1 );
		var velocity = joint.TargetVelocity;
		var torque = joint.MaxTorque;
		control.RunThink( 0.1f );
		check.True( control.Targets.Count == 0 && joint.Motor == HingeJoint.MotorMode.TargetVelocity &&
			velocity > 0 && joint.TargetVelocity == velocity && joint.MaxTorque == torque, "stock velocity and torque survive takeover" );
		motor.ForwardSignal( 0 );
		check.True( joint.Motor == HingeJoint.MotorMode.Disabled && !control.Toggle( joint ), "idle stock motor remains reserved" );
	}
}
