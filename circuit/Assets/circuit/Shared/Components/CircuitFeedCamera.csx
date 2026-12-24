/// <summary>A live camera source. Wire Camera to a monitor, directly or through an Entity selector.</summary>
[Title( "#circuit.component.feed_camera" ), Icon( "videocam" )]
public sealed class CircuitFeedCamera : CircuitComponent
{
	bool local = true;
	float fov;
	bool aimCommitted;

	/// <summary>Housing-local rotation survives saves and rotated Blueprint pastes. No client settings write it.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide]
	public Rotation AimOffset { get; set; } = Rotation.Identity;

	static bool Unit( Rotation r ) => CircuitPlacement.IsFinite( r ) &&
		Math.Abs( r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w - 1f ) <= 0.001f;

	/// <summary>The placement tool consumes its host session before calling this with a world direction.</summary>
	public bool SetAim( Connection caller, Rotation direction )
	{
		if ( !Networking.IsHost || aimCommitted || !Unit( direction ) || !this.IsValid() ||
			CircuitHost.Hooks().CanAimCamera( caller, this ) != true ) return false;
		if ( aimCommitted || !this.IsValid() || !Active || GameObject.IsDestroyed || Owner != caller ||
			IsWired( "Angle" ) || IsWired( "Position" ) ) return false;
		var offset = WorldRotation.Inverse * direction;
		if ( !Unit( offset ) ) return false;
		aimCommitted = true;
		AimOffset = Rotation.LookAt( offset.Forward, offset.Up );
		recipient = Guid.Empty;
		UpdateFeed();
		return true;
	}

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
		var physical = hasAngle ? PhysicalLens( view.Rotation ) : PhysicalLens();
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

	Rotation RestDirection() => Unit( AimOffset ) ? WorldRotation * AimOffset : WorldRotation;

	// Use the same pivot as the authored placement ghost. Only the lens rotates, never the welded base.
	static Vector3 Pivot( Transform mount ) => mount.PointToWorld( new Vector3( 2.40f, 0, 0.4f ) );

	public Transform PhysicalLens() => PhysicalLens( RestDirection() );

	/// <summary>Preview a world direction without changing the saved or broadcast pose.</summary>
	public Transform PhysicalLens( Rotation direction )
	{
		if ( !Unit( direction ) ) direction = RestDirection();
		return new Transform( Pivot( WorldTransform ) + direction.Forward * (1.03f * WorldScale.x), direction );
	}

	protected override void Think( float delta ) => UpdateFeed();

	GameObject lens;
	ModelRenderer housingRenderer;
	ModelRenderer lensRenderer;
	Model housingModel;

	// A refresh can replace the renderer while retaining the same housing.
	public static ModelRenderer ResolveRenderer( GameObject part, ModelRenderer cached )
	{
		if ( !part.IsValid() || part.IsDestroyed ) return null;
		if ( cached.IsValid() && cached.Active && cached.GameObject == part ) return cached;
		return part.GetComponent<ModelRenderer>();
	}

	// Compare the actual transform so a displaced visual is repaired even on a stationary mount.
	public static bool PositionLens( GameObject visual, Transform mount, Rotation direction )
	{
		var pivot = Pivot( mount );
		var current = visual.WorldTransform;
		if ( current.Position == pivot && current.Rotation == direction && current.Scale == mount.Scale ) return false;
		visual.WorldTransform = new Transform( pivot, direction, mount.Scale );
		return true;
	}

	void ReleaseLens()
	{
		if ( lens.IsValid() && !lens.IsDestroyed ) lens.Destroy();
		lens = null;
		lensRenderer = null;
	}

	protected override void OnUpdate()
	{
		CircuitFeedViewer.Renew();
		if ( !Scene.Camera.IsValid() ) { ReleaseLens(); return; }
		housingRenderer = ResolveRenderer( GameObject, housingRenderer );
		var body = housingRenderer?.Model;
		if ( body is null || body.IsError ||
			(body != housingModel && !CircuitDistrict.Matches( body, CircuitField.Root + "cctv.vmdl" )) )
		{
			housingModel = null;
			ReleaseLens();
			return;
		}
		housingModel = body;
		if ( lens.IsValid() && !lens.IsDestroyed )
		{
			lensRenderer = ResolveRenderer( lens, lensRenderer );
			if ( lensRenderer?.Model?.IsError != false ) { ReleaseLens(); return; }
		}
		else
		{
			var model = CircuitLooks.Model( CircuitField.Root + "cctv_lens.vmdl" );
			if ( model is null || model.IsError ) return;
			lens = new GameObject( true, "Circuit camera lens" );
			lens.NetworkMode = NetworkMode.Never;
			lens.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			lensRenderer = lens.AddComponent<ModelRenderer>();
			lensRenderer.Model = model;
		}
		PositionLens( lens, WorldTransform, HasPose ? FeedPose.Rotation : RestDirection() );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		CircuitFeedViewer.Republish();
	}

	protected override void OnDisabled()
	{
		ReleaseLens();
		housingRenderer = null;
		housingModel = null;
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
