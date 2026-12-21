/// <summary>The host must keep the highlighted component identity when eligibility changes.</summary>
public static class CircuitMechanismPickTests
{
	static GameObject Body( CircuitTestRig rig, string name, Vector3 at, bool movable )
	{
		var go = rig.Object( name, at );
		go.AddComponent<BoxCollider>().Scale = Vector3.One * 4;
		go.AddComponent<Rigidbody>().MotionEnabled = movable;
		Ownable.Set( go, Connection.Local );
		return go;
	}

	static LengthConstraintEntity Slider( CircuitTestRig rig, GameObject root, string name, Vector3 at )
	{
		var end = Body( rig, name + " load", at + Vector3.Forward * 20, true );
		var pin = new GameObject( root, true, name );
		pin.WorldPosition = at;
		var joint = pin.AddComponent<SliderJoint>();
		joint.Body = end;
		joint.MinLength = 20;
		joint.MaxLength = 20;
		var item = pin.AddComponent<LengthConstraintEntity>();
		item.Joint = joint;
		item.MinLength = 10;
		item.MaxLength = 50;
		item.Length = 0.25f;
		return item;
	}

	static HingeJoint Hinge( CircuitTestRig rig, GameObject root, string name, Vector3 at )
	{
		var arm = Body( rig, name + " arm", at + Vector3.Forward * 10, true );
		var pin = new GameObject( root, true, name );
		pin.WorldPosition = at;
		var joint = pin.AddComponent<HingeJoint>();
		joint.Body = arm;
		joint.Motor = HingeJoint.MotorMode.Disabled;
		return joint;
	}

	static bool Select( CircuitComponent control, GameObject root, Vector3 at, Guid expected )
	{
		var item = CircuitMechanism.PickExpected( control, root, at, expected );
		if ( control is CircuitHydraulicController hydraulic && item is LengthConstraintEntity length )
			return hydraulic.Toggle( length );
		return control is CircuitServo servo && item is HingeJoint hinge && servo.Toggle( hinge );
	}

	static void Hydraulic( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var control = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic", at );
		Ownable.Set( control.GameObject, Connection.Local );
		var root = Body( rig, "AZ hydraulic base", at, false );
		var first = Slider( rig, root, "AZ hydraulic A", at );
		var second = Slider( rig, root, "AZ hydraulic B", at + Vector3.Left * 24 );
		check.True( control.Eligible( first ) && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, at ) == first && CircuitMechanism.Pick( control, root, second.WorldPosition ) == second,
			"hydraulic siblings start eligible and independently pickable" );

		first.Animated = true;
		check.True( !control.Eligible( first ) && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, at ) == second, "old hydraulic hit would now select B" );
		check.True( !Select( control, root, at, first.Id ) && control.Linked.Count == 0,
			"stale hydraulic A cannot toggle B" );
		check.True( !Select( control, root, at, Guid.Empty ) && control.Linked.Count == 0,
			"empty hydraulic identity cannot toggle B" );
		check.True( Select( control, root, second.WorldPosition, second.Id ) && control.Linked.Count == 1 &&
			control.Linked.Contains( second ), "exact current hydraulic B toggles on" );
		check.True( !Select( control, root, at, first.Id ) && control.Linked.Count == 1 &&
			control.Linked.Contains( second ), "stale hydraulic A cannot toggle B off" );

		first.Animated = false;
		var oldId = first.Id;
		check.True( control.Eligible( first ) && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, second.WorldPosition ) == second, "both hydraulic siblings eligible after aim changes to B" );
		check.True( !Select( control, root, second.WorldPosition, oldId ) && control.Linked.Count == 1 &&
			control.Linked.Contains( second ), "changed hydraulic aim cannot toggle B with A's identity" );

		first.GameObject.DestroyImmediate();
		check.True( !first.IsValid() && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, at ) == second, "deleted hydraulic A leaves B pickable" );
		check.True( !Select( control, root, at, oldId ) && control.Linked.Count == 1 &&
			control.Linked.Contains( second ), "deleted hydraulic A cannot toggle selected B" );
		check.True( Select( control, root, second.WorldPosition, second.Id ) && control.Linked.Count == 0,
			"exact current hydraulic B toggles off" );
	}

	static void Servo( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var control = (CircuitServo)rig.Spawn( "physics.servo", at );
		Ownable.Set( control.GameObject, Connection.Local );
		var root = Body( rig, "AZ servo base", at, false );
		var first = Hinge( rig, root, "AZ hinge A", at );
		var second = Hinge( rig, root, "AZ hinge B", at + Vector3.Left * 24 );
		check.True( control.Eligible( first ) && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, at ) == first && CircuitMechanism.Pick( control, root, second.WorldPosition ) == second,
			"Servo siblings start eligible and independently pickable" );

		first.Motor = HingeJoint.MotorMode.TargetVelocity;
		check.True( !control.Eligible( first ) && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, at ) == second, "old hinge hit would now select B" );
		check.True( !Select( control, root, at, first.Id ) && control.Targets.Count == 0,
			"stale Servo A cannot toggle B" );
		check.True( !Select( control, root, at, Guid.Empty ) && control.Targets.Count == 0,
			"empty Servo identity cannot toggle B" );
		check.True( Select( control, root, second.WorldPosition, second.Id ) && control.Targets.Count == 1 &&
			control.Targets.Contains( second ), "exact current Servo B toggles on" );
		check.True( !Select( control, root, at, first.Id ) && control.Targets.Count == 1 &&
			control.Targets.Contains( second ), "stale Servo A cannot toggle B off" );

		first.Motor = HingeJoint.MotorMode.Disabled;
		var oldId = first.Id;
		check.True( control.Eligible( first ) && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, second.WorldPosition ) == second, "both hinges eligible after aim changes to B" );
		check.True( !Select( control, root, second.WorldPosition, oldId ) && control.Targets.Count == 1 &&
			control.Targets.Contains( second ), "changed Servo aim cannot toggle B with A's identity" );

		first.GameObject.DestroyImmediate();
		check.True( !first.IsValid() && control.Eligible( second ) &&
			CircuitMechanism.Pick( control, root, at ) == second, "deleted hinge A leaves B pickable" );
		check.True( !Select( control, root, at, oldId ) && control.Targets.Count == 1 &&
			control.Targets.Contains( second ), "deleted hinge A cannot toggle selected B" );
		check.True( Select( control, root, second.WorldPosition, second.Id ) && control.Targets.Count == 0,
			"exact current Servo B toggles off" );
	}

	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 )
			return "requires disposable solo host";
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
}
