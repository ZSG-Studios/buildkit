[Title( "#circuit.component.servo" ), Icon( "rotate_right" )]
public sealed class CircuitServo : CircuitComponent
{
	float ownTorque = 10000;
	float ownSpeed = 90;
	[Property, ClientEditable, Range( 1, 360 ), Title( "#circuit.setting.speed" )] public float Speed { get => ownSpeed; set { if ( MayEditSettings( Rpc.Caller ) ) ownSpeed = value; } }
	[Property, ClientEditable, Range( 1, 100000 ), Title( "#circuit.setting.torque" )] public float Torque { get => ownTorque; set { if ( MayEditSettings( Rpc.Caller ) ) ownTorque = value; } }
	[Property, Hide] public List<HingeJoint> Targets { get; set; } = new();
	[Property, Hide] public bool Selected { get; set; }
	// Saved, so a copy or a load knows which hinge motors this Servo left on.
	[Property, Hide] public List<HingeJoint> Driven { get; set; } = new();
	readonly List<HingeJoint> driving = new();
	readonly Dictionary<HingeJoint, float> oldTorque = new();
	readonly Dictionary<HingeJoint, float> oldTarget = new();
	// The angle each hinge had when it was taken up: where On off returns it.
	readonly Dictionary<HingeJoint, float> startAngle = new();
	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();

	public override bool Thinks => true;
	[Sync( SyncFlags.FromHost )] public float ShaftAngle { get; set; }
	GameObject rotor;
	float displayed;
	double setupUntil = Time.NowDouble + 1;

	protected override void OnUpdate()
	{
		if ( !Scene.Camera.IsValid() || !CircuitField.Uses( GameObject, "servo" ) ||
			GameObject.GetComponent<ModelRenderer>()?.Model?.IsError != false ||
			(rotor.IsValid() && rotor.GetComponent<ModelRenderer>()?.Model?.IsError != false) )
		{
			if ( rotor.IsValid() ) rotor.Destroy();
			rotor = null;
			return;
		}
		if ( !rotor.IsValid() )
		{
			if ( !CircuitField.Available( "servo_rotor" ) ) return;
			var model = CircuitLooks.Model( CircuitField.Root + "servo_rotor.vmdl" );
			if ( model is null || model.IsError ) return;
			rotor = new GameObject( true, "Circuit servo shaft" );
			rotor.NetworkMode = NetworkMode.Never;
			rotor.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			rotor.AddComponent<ModelRenderer>().Model = model;
		}
		displayed += (ShaftAngle - displayed) * Math.Clamp( Time.Delta * 24, 0, 1 );
		rotor.WorldTransform = new Transform( WorldTransform.PointToWorld( new Vector3( 0, 0, 0.65f ) ),
			WorldRotation * Rotation.FromAxis( Vector3.Forward, displayed ), WorldScale );
	}

	/// <summary>Says what is missing before it can move.</summary>
	public override string Describe() =>
		(Targets.Count == 0 ? "No hinge linked: use Link mechanisms in the spawn tool | " : "") + (WireInto( "Angle" ) is null && WireInto( "On" ) is null ? "Wire On or Angle to drive | " : "") + base.Describe();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Angle", CircuitType.Number );
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "Reverse", CircuitType.Bool );
		ports.Setting( "Speed", CircuitType.Number );
		ports.Output( "AngleNow", CircuitType.Number );
		ports.Output( "Reached", CircuitType.Bool );
		ports.Output( "Count", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
		ports.Setting( "Torque", CircuitType.Number );
	}

	protected override void Evaluate()
	{
		if ( IsWired( "On" ) ) power.Read( Bool( "On" ), ToggleOn );
	}

	// A wired On goes to the Angle, or to the hinge's far limit (Reverse: its near one; 90 degrees
	// without limits) and back to where it started while off. Without On the Angle drives.
	float Goal( HingeJoint joint, bool on )
	{
		var reverse = Bool( "Reverse" );
		if ( IsWired( "On" ) )
		{
			if ( !on ) return startAngle.TryGetValue( joint, out var start ) ? start : joint.Angle;
			if ( !IsWired( "Angle" ) )
			{
				var limited = (joint.LimitEnabled ?? (joint.MinAngle < joint.MaxAngle)) && joint.MinAngle <= joint.MaxAngle;
				if ( limited ) return reverse ? joint.MinAngle : joint.MaxAngle;
				return reverse ? -90 : 90;
			}
		}

		var angle = (float)Number( "Angle" );
		return reverse ? -angle : angle;
	}

	bool AllowedEnd( GameObject end )
	{
		// A stock attachment may carry its own Ownable, distinct from the prop it drives.
		return CircuitMechanism.Allowed( this, end ) && (end == end.Root || CircuitMechanism.Allowed( this, end.Root ));
	}

	bool StockMotor( HingeJoint joint )
	{
		// MotorTool mounts its controller on the hinge object, including when idle.
		foreach ( var motor in joint.GameObject.Components.GetAll<MotorEntity>( FindMode.EverythingInSelf ) )
			if ( motor.IsValid() && motor.Joint == joint ) return true;
		return false;
	}

	public bool Eligible( HingeJoint joint )
	{
		return joint.IsValid() && joint.Active && !joint.IsBroken && float.IsFinite( joint.Angle ) && joint.Scene == Scene && joint.Body.IsValid()
			&& AllowedEnd( joint.GameObject ) && AllowedEnd( joint.Body )
			&& (joint.AnchorBody is null || AllowedEnd( joint.AnchorBody ))
			&& (joint.Object1 is null || AllowedEnd( joint.Object1 ))
			&& (joint.Object2 is null || AllowedEnd( joint.Object2 ))
			&& !StockMotor( joint )
			&& (joint.Motor == HingeJoint.MotorMode.Disabled || (joint.Motor == HingeJoint.MotorMode.TargetAngle
				&& (Networking.IsHost ? driving.Contains( joint ) : Targets.Contains( joint ))));
	}

	public bool Toggle( HingeJoint item )
	{
		if ( !Networking.IsHost || !Eligible( item ) ) return false;
		for ( int i = Targets.Count - 1; i >= 0; i-- ) if ( !Eligible( Targets[i] ) ) Targets.RemoveAt( i );
		if ( !Targets.Remove( item ) )
		{
			if ( Targets.Count >= CircuitMechanism.Limit ) return false;
			Targets.Add( item );
		}
		Selected = true;
		RunThink( 0 );
		return true;
	}

	void Release( HingeJoint joint )
	{
		if ( joint.IsValid() && joint.Motor == HingeJoint.MotorMode.TargetAngle )
		{
			joint.Motor = HingeJoint.MotorMode.Disabled;
			joint.MaxTorque = oldTorque[joint];
			joint.TargetAngle = oldTarget[joint];
		}
		oldTorque.Remove( joint );
		oldTarget.Remove( joint );
		startAngle.Remove( joint );
		Driven.Remove( joint );
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost ) foreach ( var joint in driving ) Release( joint );
		driving.Clear();
		oldTorque.Clear();
		oldTarget.Clear();
		startAngle.Clear();
		if ( rotor.IsValid() ) rotor.Destroy();
		base.OnDisabled();
	}

	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		if ( Targets.Count > 0 || Time.NowDouble > setupUntil ) Selected = true;
		var previous = Targets.Count;
		if ( !Selected )
		{
			var root = GameObject.Root;
			var found = new List<HingeJoint>();
			foreach ( var hinge in root.Components.GetAll<HingeJoint>( FindMode.EverythingInSelfAndDescendants ) )
				if ( Eligible( hinge ) ) found.Add( hinge );
			var welded = CircuitPhysics.Welded( this );
			if ( welded.IsValid() && welded.Root != root )
				foreach ( var hinge in welded.Root.Components.GetAll<HingeJoint>( FindMode.EverythingInSelfAndDescendants ) )
					if ( Eligible( hinge ) ) found.Add( hinge );
			if ( found.Count == 1 ) Targets.Add( found[0] );
			if ( found.Count > 0 ) Selected = true;
		}
		for ( var i = Driven.Count - 1; i >= 0; i-- )
		{
			var joint = Driven[i];
			if ( driving.Contains( joint ) ) continue;
			// This motor arrived with a copy or a load. Switch it off so it can be taken up again.
			if ( joint.IsValid() && Targets.Contains( joint ) && joint.Motor == HingeJoint.MotorMode.TargetAngle )
				joint.Motor = HingeJoint.MotorMode.Disabled;
			Driven.RemoveAt( i );
		}
		for ( int i = 0; i < Targets.Count; )
		{
			var item = Targets[i];
			if ( i >= CircuitMechanism.Limit || !Eligible( item ) || Targets.IndexOf( item ) != i ) Targets.RemoveAt( i );
			else i++;
		}
		if ( previous != Targets.Count ) CircuitMechanism.Refresh( this );
		var on = !IsWired( "On" ) || power.Read( Bool( "On" ), ToggleOn );
		var rate = SettingNumber( "Speed", Speed );
		var torque = SettingNumber( "Torque", Torque );
		var active = (IsWired( "Angle" ) || IsWired( "On" )) && float.IsFinite( (float)Number( "Angle" ) )
			&& float.IsFinite( rate ) && float.IsFinite( torque );
		for ( var i = driving.Count - 1; i >= 0; i-- )
		{
			var joint = driving[i];
			if ( active && Targets.Contains( joint ) && joint.Motor == HingeJoint.MotorMode.TargetAngle ) continue;
			Release( joint );
			driving.RemoveAt( i );
		}
		var reached = active;
		int count = 0;
		foreach ( var joint in Targets )
		{
			if ( count++ == 0 ) Set( "AngleNow", (double)joint.Angle );
			if ( !active ) continue;
			if ( !driving.Contains( joint ) )
			{
				if ( joint.Motor != HingeJoint.MotorMode.Disabled ) { reached = false; continue; }
				oldTarget[joint] = joint.TargetAngle;
				oldTorque[joint] = joint.MaxTorque;
				driving.Add( joint );
				Driven.Add( joint );
				startAngle[joint] = joint.Angle;
				joint.TargetAngle = joint.Angle;
				joint.Motor = HingeJoint.MotorMode.TargetAngle;
			}
			var target = Math.Clamp( Goal( joint, on ), -360, 360 );
			if ( (joint.LimitEnabled ?? (joint.MinAngle < joint.MaxAngle)) && joint.MinAngle <= joint.MaxAngle ) target = Math.Clamp( target, joint.MinAngle, joint.MaxAngle );
			var step = Math.Clamp( rate, 1, 360 ) * (float.IsFinite( delta ) ? Math.Max( delta, 0 ) : 0);
			joint.MaxTorque = Math.Clamp( torque, 1, 100000 );
			joint.TargetAngle += Math.Clamp( target - joint.TargetAngle, -step, step );
			if ( Math.Abs( target - joint.Angle ) > 1 ) reached = false;
		}
		if ( count == 0 ) Set( "AngleNow", 0.0 );
		ShaftAngle = MathF.Round( (float)Output( "AngleNow" ).Number * 2 ) * 0.5f;
		Set( "Count", (double)count );
		Set( "Reached", count > 0 && reached );
		Set( "Active", active && on && count > 0 );
	}
}
