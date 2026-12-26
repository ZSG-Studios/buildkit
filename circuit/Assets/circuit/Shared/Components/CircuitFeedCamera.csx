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

	/// <summary>On for every newly placed camera, so a sensor's Position is a place in the world. Saves and
	/// Blueprints from before don't have it, and theirs stays an offset where Relative says so.</summary>
	[Property, Hide]
	public bool WorldPlaces { get; set; }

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
		UpdateFeed( true );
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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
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
		set { if ( MayEditSettings( Rpc.Caller ) ) fov = float.IsFinite( value ) && value > 0 ? Math.Clamp( value, 10, 150 ) : 0; }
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

	// What the wire into an input brings, when that is an object itself.
	GameObject WiredObject( string input, out CircuitComponent from, out CircuitValue sent )
	{
		var wire = WireInto( input );
		from = wire?.Source as CircuitComponent;
		sent = from.IsValid() ? from.Output( wire.Output )?.First() : null;
		return sent is not null && sent.Type == CircuitType.Entity ? sent.Entity : null;
	}

	// Position holds a place in the world: an object, or a sensor's reading of where something is.
	bool PlaceWired()
	{
		if ( WiredObject( "Position", out var from, out var sent ).IsValid() ) return true;
		if ( sent is null || sent.Type == CircuitType.Entity ) return false;
		return WorldPlaces && from is CircuitTargetFinder or CircuitRanger or CircuitGps or CircuitObjectInfo or CircuitPlayerInfo &&
			string.Equals( WireInto( "Position" ).Output, "Position", StringComparison.OrdinalIgnoreCase );
	}

	// The way from the lens to a place; a place of zero is a sensor with nothing to report.
	Rotation? Toward( Vector3 place )
	{
		var to = place - Pivot( WorldTransform );
		if ( place.IsNearZeroLength || !CircuitPlacement.IsFinite( to ) || to.Length < 1f ) return null;
		return Rotation.LookAt( to.Normal );
	}

	public Transform View()
	{
		var input = new Transform( Vector( "Position" ), Angle( "Angle" ).ToRotation() );
		var view = Relative ? WorldTransform.ToWorld( input ) : input;
		var hasPosition = IsWired( "Position" );
		var hasAngle = IsWired( "Angle" );

		// An object wired into Angle is looked at, whatever Relative says: its own facing means nothing here.
		var watched = WiredObject( "Angle", out var from, out var sent );
		Vector3? look = null;
		if ( sent?.Type == CircuitType.Entity )
		{
			// The same rule about hidden players as any wire. Not known this tick: keep the picture as it is.
			var seen = watched.IsValid() ? CircuitSight.Convert( from, this, sent, CircuitType.Vector ) : CircuitValue.Default( CircuitType.Vector );
			if ( seen is null && Placed ) return FeedPose;
			look = seen?.Vector ?? Vector3.Zero;
			hasAngle = false;
		}

		// A place in the world is never an offset from the camera, so Relative doesn't apply to it. With no
		// Angle the camera stays where it is and looks there; with one it looks from there.
		if ( Relative && hasPosition && PlaceWired() )
		{
			var place = Vector( "Position" );
			if ( !hasAngle )
			{
				look ??= place;
				hasPosition = false;
			}
			else view = new Transform( place, view.Rotation );
		}

		if ( look is { } target && Toward( target ) is { } aim )
		{
			var lensView = PhysicalLens( aim );
			return Bounded( new Transform( hasPosition ? view.Position : lensView.Position,
				hasPosition ? Rotation.LookAt( (target - view.Position).Normal ) : lensView.Rotation ) );
		}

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

	/// <summary>The tag a camera's own parts carry, which its picture leaves out. At most 32 characters.</summary>
	public static string OwnTag( Guid camera ) => "cam_" + camera.ToString( "N" ).Substring( 0, 28 );

	// A pasted copy may arrive with the original's tag, which would hide it from the original's picture.
	void TagOwn( GameObject part )
	{
		var own = OwnTag( GameObject.Id );
		if ( part.Tags.Has( own ) ) return;
		foreach ( var old in part.Tags.TryGetAll().Where( x => x.StartsWith( "cam_" ) ).ToList() ) part.Tags.Remove( old );
		part.Tags.Add( own );
	}

	protected override void OnUpdate()
	{
		TagOwn( GameObject );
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
		TagOwn( lens );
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
		nextSend = 0;
		base.OnDisabled();
	}

	double nextSend;

	/// <summary>Where the picture is taken from. Synced to everyone, so late joiners have it and a client
	/// copy that went off and on keeps it. The default, with no rotation, means none was set yet.</summary>
	[Sync( SyncFlags.FromHost )]
	public Transform FeedPose { get; set; }

	/// <summary>Whether there is a picture to take, on any machine. Who may see it is up to the Screen or tablet.</summary>
	public bool HasPose => Active && Broadcasting && Placed;

	bool Placed
	{
		get
		{
			var r = FeedPose.Rotation;
			return r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w > 0.5f;
		}
	}

	public static bool PoseChanged( Transform previous, Transform next ) =>
		next.Position.Distance( previous.Position ) >= 0.01f || next.Rotation.Distance( previous.Rotation ) >= 0.1f;

	// At most 20 changes a second, and none while the view is still or off.
	void UpdateFeed( bool now = false )
	{
		if ( !Networking.IsHost ) return;
		if ( !Broadcasting ) { nextSend = 0; return; }
		var time = Time.NowDouble;
		if ( !now && time < nextSend ) return;
		nextSend = time + 0.05;
		var pose = View();
		if ( now || !Placed || PoseChanged( FeedPose, pose ) ) FeedPose = pose;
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
