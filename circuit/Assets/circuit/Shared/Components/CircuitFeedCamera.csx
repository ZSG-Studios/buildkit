/// <summary>A live camera source. Wire Camera to a monitor, directly or through an Entity selector.</summary>
[Title( "#circuit.component.feed_camera" ), Icon( "videocam" )]
public sealed class CircuitFeedCamera : CircuitComponent
{
	bool local = true;
	float fov;

	/// <summary>
	/// Whether Position and Angle are relative to the controller (else world space).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => local;
		set
		{
			local = value;
			Refresh();
		}
	}

	/// <summary>
	/// The view's field of view in degrees (10–150), or 0 for the Screen default of 75 degrees.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.fov" ), Range( 0, 150 )]
	public float Fov
	{
		get => fov;
		set => fov = float.IsFinite( value ) && value > 0 ? Math.Clamp( value, 10, 150 ) : 0;
	}

	public override bool Thinks => true;

	[SignalInput]
	public bool Off { get => Bool( "Off" ); set => Receive( "Off", value ); }

	[Sync( SyncFlags.FromHost )]
	public bool Broadcasting { get; set; }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Position", CircuitType.Vector );
		ports.Input( "Angle", CircuitType.Angle );
		ports.Input( "Off", CircuitType.Bool );
		ports.Output( "Camera", CircuitType.Entity );
	}

	public Transform View()
	{
		var input = new Transform( Vector( "Position" ), Angle( "Angle" ).ToRotation() );
		var view = Relative ? WorldTransform.ToWorld( input ) : input;
		var hasPosition = IsWired( "Position" );
		var hasAngle = IsWired( "Angle" );
		if ( hasPosition && hasAngle ) return Bounded( view );
		var physical = PhysicalLens();
		return Bounded( new Transform( hasPosition ? view.Position : physical.Position, hasAngle ? view.Rotation : physical.Rotation ) );
	}

	Transform Bounded( Transform view )
	{
		var offset = view.Position - WorldPosition;
		var max = CircuitHost.Limits().MaxCameraDistance;
		if ( !float.IsFinite( max ) || max < 0 ) max = 0;
		if ( !CircuitPlacement.IsFinite( offset ) ) offset = Vector3.Zero;
		if ( offset.Length > max ) offset = offset.Normal * max;
		var turned = CircuitPlacement.IsFinite( view.Rotation ) ? view.Rotation : WorldRotation;

		return new Transform( WorldPosition + offset, turned );
	}

	// The authored lens looks along local +X, including the housing scale.
	public Transform PhysicalLens() =>
		new Transform( WorldTransform.PointToWorld( new Vector3( 3.43f, 0, 0 ) ), WorldRotation );

	protected override void Think( float delta ) => UpdateFeed();

	GameObject lens;
	Vector3 travel;

	protected override void OnUpdate()
	{
		if ( !Scene.Camera.IsValid() || !CircuitField.Uses( GameObject, "cctv" ) ||
			GameObject.GetComponent<ModelRenderer>()?.Model?.IsError != false ||
			(lens.IsValid() && lens.GetComponent<ModelRenderer>()?.Model?.IsError != false) )
		{
			if ( lens.IsValid() ) lens.Destroy();
			lens = null;
			return;
		}
		if ( !lens.IsValid() )
		{
			if ( !CircuitField.Available( "cctv_lens" ) ) return;
			var model = CircuitLooks.Model( CircuitField.Root + "cctv_lens.vmdl" );
			if ( model is null || model.IsError ) return;
			lens = new GameObject( true, "Circuit camera lens" );
			lens.NetworkMode = NetworkMode.Never;
			lens.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			lens.AddComponent<ModelRenderer>().Model = model;
		}
		var aim = HasPose ? FeedPose.Rotation.Forward : WorldRotation.Forward;
		var local = WorldRotation.Inverse * aim;
		var desired = new Vector3( 0, local.y, local.z ) * 0.26f;
		travel += (desired - travel) * Math.Clamp( Time.Delta * 16f, 0, 1 );
		lens.WorldTransform = new Transform( WorldTransform.PointToWorld( new Vector3( 2.40f, 0, 0 ) + travel ), WorldRotation, WorldScale );
	}

	protected override void OnDisabled()
	{
		if ( lens.IsValid() ) lens.Destroy();
		poseOwner = Guid.Empty;
		recipient = Guid.Empty;
		base.OnDisabled();
	}

	Guid recipient;
	Transform sent;
	double nextSend;
	public Transform FeedPose { get; private set; }
	Guid poseOwner;
	bool sentWhileNetworked;
	public bool HasPose => Broadcasting && poseOwner != Guid.Empty && Connection.Local?.Id == poseOwner && Owner?.Id == poseOwner;

	public static bool PoseChanged( Transform previous, Transform next ) =>
		next.Position.Distance( previous.Position ) >= 0.01f || next.Rotation.Distance( previous.Rotation ) >= 0.1f;

	void UpdateFeed()
	{
		if ( !Networking.IsHost ) return;
		var owner = Owner;
		if ( !Broadcasting || owner is null ) { recipient = Guid.Empty; poseOwner = Guid.Empty; return; }
		var now = Time.NowDouble;
		var sameRecipient = recipient == owner.Id && sentWhileNetworked == GameObject.Network.Active;
		if ( now < nextSend && sameRecipient ) return;
		nextSend = now + 0.05;
		var pose = View();
		if ( sameRecipient && !PoseChanged( sent, pose ) ) return;
		sent = pose;
		recipient = owner.Id;
		sentWhileNetworked = GameObject.Network.Active;
		if ( Connection.Local == owner )
		{
			FeedPose = pose;
			poseOwner = owner.Id;
		}
		else if ( sentWhileNetworked )
		{
			using ( Rpc.FilterInclude( owner ) ) SetFeedPose( owner.Id, pose.Position, pose.Rotation );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void SetFeedPose( Guid intended, Vector3 position, Rotation rotation )
	{
		FeedPose = new Transform( position, rotation );
		poseOwner = intended;
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		Broadcasting = !Off;
		FieldText = Broadcasting ? "LIVE" : "OFF";
		UpdateFeed();
		Set( "Camera", CircuitValue.Of( Broadcasting ? GameObject : (GameObject)null ) );
	}
}
