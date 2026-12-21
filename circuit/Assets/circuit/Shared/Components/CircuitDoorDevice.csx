/// <summary>Hardware attached to an existing door. The host game owns all movement and lock decisions.</summary>
[Title( "#circuit.component.door" ), Icon( "door_front" )]
public sealed class CircuitDoorDevice : CircuitComponent, Component.IPressable
{
	[Property, Hide, Sync( SyncFlags.FromHost )] public string Hardware { get; set; } = "bare";
	[Property, Hide, Sync( SyncFlags.FromHost )] public float Height { get; set; }
	[Property, Hide, Sync( SyncFlags.FromHost )] public float Offset { get; set; }
	[Property, Hide, Sync( SyncFlags.FromHost )] public int Side { get; set; } = 1;

	readonly CircuitKeypadInput digits = new();
	int held;
	float denied;
	float refresh;
	string previous;
	Connection previousOwner;
	bool showingKeys;

	public override bool Thinks => true;

	[Property, Hide, Sync( SyncFlags.FromHost )] public int District { get; set; }

	public void Configure( string hardware, float height, float offset, int side, int district = 0 )
	{
		if ( !Networking.IsHost ) return;
		CircuitDoorAccess.Hooks().Forget?.Invoke( this );
		CatalogId = "control.door";
		Hardware = hardware;
		District = district;
		Height = float.IsFinite( height ) ? Math.Clamp( height, -512f, 512f ) : 0f;
		Offset = float.IsFinite( offset ) ? Math.Clamp( offset, -512f, 512f ) : 0f;
		Side = side < 0 ? -1 : 1;
		previousOwner = Owner;
		previous = Hardware;
		digits.Clear();
		denied = 0;
		if ( Active ) Publish();
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Open", CircuitType.Bool );
		ports.Input( "Close", CircuitType.Bool );
		ports.Input( "Lock", CircuitType.Bool );
		ports.Input( "Unlock", CircuitType.Bool );
		ports.Output( "IsOpen", CircuitType.Bool );
		ports.Output( "Locked", CircuitType.Bool );
		ports.Output( "Denied", CircuitType.Bool );
	}

	void Publish()
	{
		Set( "IsOpen", CircuitDoorApi.Open( GameObject ) );
		Set( "Locked", CircuitDoorApi.Locked( GameObject ) );
		Set( "Denied", denied > 0 );
		refresh = 0.1f;
	}

	public void Report( bool accepted )
	{
		if ( !Networking.IsHost || !Active ) return;
		denied = accepted ? 0f : 0.5f;
		Publish();
	}

	// A saved high describes the resting level, not a new command. Only the
	// host's attachment and first-source paths prime these individual bits.
	public void SampleRestoredInput( string input )
	{
		if ( !Networking.IsHost || !Bool( input ) ) return;
		if ( input == "Open" ) held |= 1;
		else if ( input == "Close" ) held |= 2;
		else if ( input == "Lock" ) held |= 4;
		else if ( input == "Unlock" ) held |= 8;
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost || !Active || CatalogId != "control.door" ) return;
		var high = (Bool( "Open" ) ? 1 : 0) | (Bool( "Close" ) ? 2 : 0) |
			(Bool( "Lock" ) ? 4 : 0) | (Bool( "Unlock" ) ? 8 : 0);
		var rise = high & ~held;
		held = high;
		if ( rise == 0 ) { Publish(); return; }
		// Close and lock take precedence over a conflicting request.
		var ok = true;
		if ( (rise & 2) != 0 ) ok = Drive( "Close", "close" );
		if ( (rise & 4) != 0 ) ok = Drive( "Lock", "lock" ) && ok;
		else if ( (rise & 8) != 0 && (high & 4) == 0 ) ok = Drive( "Unlock", "unlock" ) && ok;
		if ( (rise & 1) != 0 && (high & 6) == 0 ) ok = Drive( "Open", "open" ) && ok;
		Report( ok );
	}

	readonly HashSet<CircuitPort> drivers = new();

	/// <summary>Resolve every contributor at the instant of use. Even a low Any input must belong to the same caller.</summary>
	public static Connection Driver( CircuitComponent door, string port, HashSet<CircuitPort> seen, bool requireHigh )
	{
		seen.Clear();
		if ( !Networking.IsHost || !door.IsValid() || !door.Active || door.GameObject.IsDestroyed ) return null;
		var input = door.Ports.FindInput( port );
		if ( input == null || input.Type != CircuitType.Bool ) return null;
		var caller = door.Owner;
		var mode = -1;
		var high = false;
		foreach ( var wire in door.Wires )
		{
			if ( wire == null || !string.Equals( wire.Input, port, StringComparison.OrdinalIgnoreCase ) ) continue;
			if ( !wire.IsLive || wire.Source is not CircuitComponent source || source == door ||
				!source.Active || source.Scene != door.Scene || string.IsNullOrEmpty( wire.Output ) ) return null;
			var owner = source.Owner;
			if ( owner == null || (caller != null && owner != caller) ) return null;
			caller = owner;
			var output = source.Ports.FindOutput( wire.Output );
			if ( output == null || output.Value == null || !CircuitPort.Compatible( output, input ) || !seen.Add( output ) ) return null;
			if ( mode == -1 )
			{
				mode = wire.Combine;
				if ( !CircuitCombine.Valid( mode, input ) ) return null;
				high = mode == CircuitCombine.All;
			}
			else if ( mode == CircuitCombine.Single || wire.Combine != mode ) return null;
			if ( requireHigh )
			{
				var on = output.Value.To( CircuitType.Bool ).IsOn;
				high = mode == CircuitCombine.All ? high && on : high || on;
			}
		}
		if ( mode == -1 || (requireHigh && !high) || caller == null || caller.Id == Guid.Empty ||
			Connection.Find( caller.Id ) != caller ) return null;
		return caller;
	}

	bool Drive( string port, string action )
	{
		var caller = Driver( this, port, drivers, true );
		return caller != null && CircuitDoorApi.Allowed( GameObject, caller, action ) &&
			Driver( this, port, drivers, true ) == caller && CircuitDoorApi.Act( GameObject, caller, action );
	}

	protected override void Think( float delta )
	{
		if ( !Networking.IsHost || CatalogId != "control.door" ) return;
		if ( previousOwner != Owner || previous != Hardware )
		{
			CircuitDoorAccess.Hooks().Forget?.Invoke( this );
			previousOwner = Owner;
			previous = Hardware;
		}
		refresh -= delta;
		var pulse = denied > 0;
		if ( pulse ) denied = Math.Max( 0f, denied - delta );
		if ( refresh <= 0 || (pulse && denied == 0) ) Publish();
	}

	public Transform KeypadFace()
	{
		var pose = CircuitDoorMount.Pose( GameObject, Height, Offset, Side, Hardware );
		var body = CircuitDoorMount.KeypadBody( pose, District );
		if ( body.Scale.x <= 0 ) return body;
		// The casting front is at local X .99. The keys travel over the outer .34.
		return new Transform( body.PointToWorld( new Vector3( 0.65f, 0, 0 ) ), body.Rotation,
			body.Scale * new Vector3( 0.34f, 7, 10 ) );
	}

	// -2 means no usable hit. -1 is the door itself or a gap on the pad.
	public int Aim( Player player )
	{
		if ( !player.IsValid() || !player.Active || player.Scene != Scene ) return -2;
		var ray = player.EyeTransform.ForwardRay;
		var hit = Scene.Trace.Ray( ray.Position, ray.Project( 128f ) ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !hit.Hit || !hit.GameObject.IsValid() || hit.GameObject.Root != GameObject ) return -2;
		if ( Hardware != "keypad" ) return -1;
		return CircuitKeypadLayout.PickFace( KeypadFace(), ray, true );
	}

	public bool CanPress( IPressable.Event e ) => Active;
	public bool Pressing( IPressable.Event e ) => false;
	public void Release( IPressable.Event e ) { }

	public bool Press( IPressable.Event e )
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !e.Source.IsValid() || e.Source.GameObject.Root != player.GameObject.Root ) return false;
		var key = Aim( player );
		if ( key == -2 ) return false;
		if ( Hardware != "keypad" ) Submit( -1, 0 );
		else
		{
			if ( key < 0 ) return false;
			CircuitKeypadFace.Press( this, key );
			var entry = digits.Tap( key, Owner is null || Owner == Connection.Local, Time.NowDouble );
			if ( entry >= 0 ) Submit( key, entry );
		}
		return true;
	}

	[Rpc.Host]
	public void Submit( int key, int entry )
	{
		CircuitDoorAccess.Hooks().Submit?.Invoke( new CircuitDoorPress { Device = this, Caller = Rpc.Caller, Key = key, Entry = entry } );
	}

	protected override void OnUpdate()
	{
		var fitting = CircuitDoorHardware.Update( this, Hardware, Height, Offset, Side, District );
		if ( fitting is null || Hardware != "keypad" || !Scene.Camera.IsValid() || Connection.Local is null )
		{
			if ( !showingKeys ) return;
			showingKeys = false;
			digits.Clear();
			CircuitKeypadFace.Release( this );
			fitting?.SyncKeys();
			return;
		}
		showingKeys = true;
		var face = KeypadFace();
		var key = face.Position.Distance( Scene.Camera.WorldPosition ) <= 192f ? Aim( Player.FindLocalPlayer() ) : -2;
		digits.Refresh( key != -2, Time.NowDouble );
		CircuitKeypadFace.UpdateFace( this, key < 0 ? -1 : key, digits.Display( Time.NowDouble ), face );
		fitting.SyncKeys();
	}

	public void Reply( Connection viewer, int result )
	{
		if ( !Networking.IsHost || viewer is null ) return;
		if ( viewer == Connection.Local ) digits.Feedback( result, Time.NowDouble );
		else using ( Rpc.FilterInclude( viewer ) ) ShowResult( result );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowResult( int result ) => digits.Feedback( result, Time.NowDouble );

	protected override void OnEnabled()
	{
		previousOwner = Owner;
		previous = Hardware;
		base.OnEnabled();
	}

	protected override void OnDisabled()
	{
		CircuitDoorHardware.Release( this );
		CircuitKeypadFace.Release( this );
		showingKeys = false;
		digits.Clear();
		if ( Networking.IsHost ) CircuitDoorAccess.Hooks().Forget?.Invoke( this );
		held = 0;
		denied = 0;
		base.OnDisabled();
	}
}
