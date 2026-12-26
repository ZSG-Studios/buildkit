/// <summary>The host's way to remove one map fitting.</summary>
public class CircuitFittingRemover
{
	public virtual void Remove( Connection caller, GameObject hit ) { }
}

/// <summary>Hardware attached to an existing door. The host game owns all movement and lock decisions.</summary>
[Title( "#circuit.component.door" ), Icon( "door_front" )]
public sealed class CircuitDoorDevice : CircuitComponent, Component.IPressable
{
	[Property, Hide, Sync( SyncFlags.FromHost )] public string Hardware { get; set; } = "bare";
	[Property, Hide, Sync( SyncFlags.FromHost )] public int District { get; set; }
	[Property, Hide, Sync( SyncFlags.FromHost )] public int UnlockSeconds { get; set; } = 5;
	public double UnlockUntil { get; set; }

	[Property, Hide, Sync( SyncFlags.FromHost )] public GameObject PairedLeaf { get; set; }
	[Sync( SyncFlags.FromHost )] public Guid MapInstaller { get; set; }
	public bool MapLockHeld { get; set; }
	public bool RelockPending { get; set; }
	public bool ManualLockPending { get; set; }
	public bool AutomaticLock { get; set; }
	// Host-only, never saved or copied. A locked bit alone is not authority to release it.
	Connection lockWriter;
	CircuitDoorMotion lockedMotion;
	Sandbox.Mapping.Door lockedLeaf;
	Sandbox.Mapping.Door lockedPeer;

	internal void RecordLock( Connection writer, CircuitDoorMotion motion, Sandbox.Mapping.Door native )
	{
		lockWriter = writer;
		lockedMotion = motion;
		lockedLeaf = native;
		lockedPeer = native.IsValid() ? native.LinkedDoor : null;
		MapLockHeld = writer is not null && MapInstaller == writer.Id;
		AutomaticLock = false;
	}

	internal bool HoldsLock( Connection caller )
	{
		if ( caller is null || caller != lockWriter || !Active || GameObject.IsDestroyed ) return false;
		if ( lockedMotion is not null )
			return lockedMotion.IsValid() && lockedMotion.Active && lockedMotion.Secured && lockedMotion.Turn == 0 &&
				lockedMotion.GameObject == GameObject && !CircuitNativeDoor.Has( GameObject ) &&
				GameObject.GetComponent<CircuitDoorMotion>( true ) == lockedMotion;
		return lockedLeaf.IsValid() && lockedLeaf.Active && lockedLeaf.GameObject == GameObject &&
			GameObject.GetComponent<Sandbox.Mapping.Door>( true ) == lockedLeaf && lockedLeaf.IsLocked &&
			lockedLeaf.LinkedDoor == lockedPeer && (lockedPeer is null ? PairedLeaf is null :
				lockedPeer.IsValid() && lockedPeer.Active && lockedPeer.IsLocked && lockedPeer.LinkedDoor == lockedLeaf &&
				lockedPeer.GameObject == PairedLeaf && PairedLeaf.GetComponent<Sandbox.Mapping.Door>( true ) == lockedPeer);
	}

	internal bool HoldsMapLock() => MapLockHeld && lockWriter is not null && lockWriter.Id == MapInstaller &&
		HoldsLock( lockWriter );
	public bool BackDetailed { get; private set; }

	readonly CircuitKeypadInput digits = new();
	int held;
	float denied;
	float refresh;
	string previous;
	Connection previousOwner;
	bool showingKeys;
	Player keypadViewer;

	public override bool Thinks => true;

	public void Configure( string hardware, int district = 0, int unlockSeconds = 5 )
	{
		if ( !Networking.IsHost || !CircuitDoorInstall.Valid( hardware ) || !CircuitDistrict.Valid( district ) || !CircuitDoorInstall.ValidSeconds( unlockSeconds ) ) return;
		CircuitDoorAccess.Hooks().Release( this );
		CatalogId = "control.door";
		Hardware = hardware;
		District = district;
		UnlockSeconds = hardware == "key" ? 5 : unlockSeconds;
		UnlockUntil = 0;
		RelockPending = ManualLockPending = false;
		RecordLock( null, null, null );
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
		ports.Input( "Toggle", CircuitType.Bool );
		ports.Input( "Filter", CircuitType.Entity );
		// Keypad hardware only: replaces the PIN set at the keypad.
		ports.Any( "PIN", true );
		ports.Output( "IsOpen", CircuitType.Bool );
		ports.Output( "Locked", CircuitType.Bool );
		ports.Output( "Denied", CircuitType.Bool );
		ports.Output( "User", CircuitType.Entity );
		ports.Output( "Picked", CircuitType.Bool );
		ports.Output( "Hacked", CircuitType.Bool );
	}

	float picked;
	float hacked;
	int? wiredPin;

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ClearEntry() => digits.Clear();

	/// <summary>Host: <paramref name="caller"/> used the fitting. Says who, and whether the Filter lets them.</summary>
	public bool Admit( Connection caller )
	{
		var pawn = Player.FindForConnection( caller )?.GameObject;
		Set( "User", CircuitValue.Of( pawn ) );
		// The owner always passes their own filter. A fitting on a map door belongs to who fitted it.
		var mine = MapInstaller != Guid.Empty ? caller?.Id == MapInstaller : caller is not null && caller == Owner;
		return mine || FilterAllows( "Filter", pawn );
	}

	/// <summary>Host: a lockpick (not electronic) or hackpad opened this lock.</summary>
	public void ReportForced( GameObject actor, bool electronic )
	{
		if ( !Networking.IsHost || !Active ) return;
		Set( "User", CircuitValue.Of( actor ) );
		if ( electronic ) hacked = 0.5f;
		else picked = 0.5f;
		Set( "Picked", picked > 0 );
		Set( "Hacked", hacked > 0 );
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
		else if ( input == "Toggle" ) held |= 16;
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost || !Active || CatalogId != "control.door" ) return;
		var pin = CircuitPinWire.Read( this );
		if ( pin != wiredPin )
		{
			wiredPin = pin;
			ClearEntry();
		}
		var high = (Bool( "Open" ) ? 1 : 0) | (Bool( "Close" ) ? 2 : 0) |
			(Bool( "Lock" ) ? 4 : 0) | (Bool( "Unlock" ) ? 8 : 0) | (Bool( "Toggle" ) ? 16 : 0);
		var rise = high & ~held;
		held = high;
		if ( rise == 0 ) { Publish(); return; }
		// Close and lock take precedence over a conflicting request.
		var ok = true;
		if ( (rise & 2) != 0 ) ok = Drive( "Close", "close" );
		if ( (rise & 4) != 0 ) ok = Drive( "Lock", "lock" ) && ok;
		else if ( (rise & 8) != 0 && (high & 4) == 0 ) ok = Drive( "Unlock", "unlock" ) && ok;
		if ( (rise & 1) != 0 && (high & 6) == 0 ) ok = Drive( "Open", "open" ) && ok;
		if ( (rise & 16) != 0 && (high & 7) == 0 )
			ok = Drive( "Toggle", CircuitDoorApi.Open( GameObject ) ? "close" : "open" ) && ok;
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
		if ( door is CircuitDoorDevice fitted && fitted.MapInstaller != Guid.Empty )
		{
			caller = Connection.Find( fitted.MapInstaller );
			if ( caller is null || door.Owner is not null ) return null;
		}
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
		if ( MapInstaller != Guid.Empty && Connection.Find( MapInstaller ) is null )
		{
			CircuitNativeDoor.RetireClaim( this );
			return;
		}
		if ( lockWriter is not null && !HoldsLock( lockWriter ) ) RecordLock( null, null, null );
		if ( previousOwner != Owner || previous != Hardware )
		{
			CircuitDoorAccess.Hooks().Release( this );
			UnlockUntil = 0;
			RelockPending = ManualLockPending = false;
			RecordLock( null, null, null );
			previousOwner = Owner;
			previous = Hardware;
		}
		if ( RelockPending ) CircuitDoorAccess.Hooks().Advance( this );
		refresh -= delta;
		var pulse = denied > 0;
		if ( pulse ) denied = Math.Max( 0f, denied - delta );
		if ( picked > 0 && (picked = Math.Max( 0f, picked - delta )) == 0 ) Set( "Picked", false );
		if ( hacked > 0 && (hacked = Math.Max( 0f, hacked - delta )) == 0 ) Set( "Hacked", false );
		var user = Output( "User" )?.Entity;
		if ( user is not null && !user.IsValid() ) Set( "User", CircuitValue.Of( (GameObject)null ) );
		if ( refresh <= 0 || (pulse && denied == 0) ) Publish();
	}

	public Transform KeypadFace() => KeypadFace( false );

	public Transform KeypadFace( bool back )
	{
		var pose = back ? CircuitDoorMount.BackPose( GameObject, Hardware ) : CircuitDoorMount.Pose( GameObject, Hardware );
		var body = CircuitDoorMount.KeypadBody( pose, District );
		if ( body.Scale.x <= 0 ) return body;
		// The casting front is at local X .99. The keys travel over the outer .34.
		return new Transform( body.PointToWorld( new Vector3( 0.65f, 0, 0 ) ), body.Rotation,
			body.Scale * new Vector3( 0.34f, 7, 10 ) );
	}

	// The native leaf keeps its own IPressable. Only the local, unsaved
	// fitting gets a trigger, retired with the corresponding visual.
	public static void AddPressTarget( Component device, GameObject fitting, Model model, bool back = false )
	{
		if ( device is not CircuitDoorDevice door || !CircuitNativeDoor.Has( door.GameObject ) ||
			!fitting.IsValid() || fitting.NetworkMode != NetworkMode.Never || model is null || model.IsError ) return;
		// Only the integrated body owns Use. The idle keys are visual only.
		if ( model != CircuitDoorMount.PartModel( door.Hardware, 0, door.District, CircuitDoorMount.Reverse( door.GameObject, CircuitDoorMount.Pose( door.GameObject, door.Hardware ) ) != back ) ) return;
		// One trigger finds the housing. CanPress and the host both trace
		// the actual key face or the low lever area before accepting Use.
		var bounds = model.Bounds;
		var box = fitting.AddComponent<BoxCollider>( false );
		box.IsTrigger = true;
		box.Center = bounds.Center;
		box.Scale = bounds.Size;
		fitting.AddComponent<CircuitDoorPressTarget>().Device = door;
		box.Enabled = true;
	}

	static BBox PressBounds( Model model, string hardware )
	{
		var bounds = model.Bounds;
		if ( hardware != "keypad" && hardware != "smart" ) return bounds;
		return new BBox( bounds.Mins.WithZ( Math.Max( bounds.Mins.z, -1.8f ) ),
			bounds.Maxs.WithZ( Math.Min( bounds.Maxs.z, 1.7f ) ) );
	}

	bool HitsPart( Ray ray, bool back )
	{
		var pose = back ? CircuitDoorMount.BackPose( GameObject, Hardware ) : CircuitDoorMount.Pose( GameObject, Hardware );
		var reverse = CircuitDoorMount.Reverse( GameObject, CircuitDoorMount.Pose( GameObject, Hardware ) ) != back;
		var model = CircuitDoorMount.PartModel( Hardware, 0, District, reverse );
		if ( model is null || model.IsError ) return false;
		var part = CircuitDoorMount.PartPose( pose, Hardware, model, 0, District, reverse );
		if ( part.Scale.x <= 0 || Vector3.Dot( ray.Forward, part.Rotation.Forward ) >= 0 ) return false;
		var start = part.PointToLocal( ray.Position );
		var end = part.PointToLocal( ray.Project( 128f ) );
		var local = new Ray( start, (end - start).Normal );
		float distance;
		var bounds = PressBounds( model, Hardware );
		return bounds.Size.z > 0 && bounds.Trace( local, start.Distance( end ), out distance );
	}

	// Separate the Smart reader above the lever, in casting coordinates on either side.
	public static bool HitsReader( Transform pose, Ray ray )
	{
		if ( pose.Scale.x <= 0 || Vector3.Dot( ray.Forward, pose.Rotation.Forward ) >= 0 ) return false;
		var start = pose.PointToLocal( ray.Position );
		var end = pose.PointToLocal( ray.Project( 128f ) );
		var reader = new BBox( new Vector3( 1.3f, -1.72f, 2.2f ), new Vector3( 1.91f, 1.72f, 7.2f ) );
		float distance;
		return reader.Trace( new Ray( start, (end - start).Normal ), start.Distance( end ), out distance );
	}

	// -3 requests Smart authorization, -2 misses the fitting, -1 is a manual handle press.
	public int Aim( Player player ) => TraceAim( player, false );

	int TraceAim( Player player, bool keypadOnly )
	{
		if ( !player.IsValid() || !player.Active || player.Scene != Scene ) return -2;
		var ray = player.EyeTransform.ForwardRay;
		var hit = Scene.Trace.Ray( ray.Position, ray.Project( 128f ) ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !hit.Hit || CircuitDoorApi.Resolve( hit.Collider?.GameObject ?? hit.GameObject ) != GameObject ) return -2;
		var front = CircuitDoorMount.Pose( GameObject, Hardware );
		if ( front.Scale.x <= 0 ) return -2;
		var back = Vector3.Dot( ray.Forward, front.Rotation.Forward ) > 0;
		if ( Hardware == "keypad" )
		{
			var key = CircuitKeypadLayout.PickSurface( KeypadFace( back ), ray, true );
			if ( keypadOnly ) return key;
			if ( key >= 0 ) return key;
		}
		else if ( Hardware == "smart" )
		{
			if ( HitsReader( back ? CircuitDoorMount.BackPose( GameObject, Hardware ) : front, ray ) ) return -3;
		}
		else if ( !CircuitNativeDoor.Has( GameObject ) ) return -1;
		return HitsPart( ray, back ) ? -1 : -2;
	}

	public bool CanPress( IPressable.Event e ) => Active && !CircuitNativeDoor.Has( GameObject );
	public bool Pressing( IPressable.Event e ) => false;
	public void Release( IPressable.Event e ) { }

	// Sandbox shows a returned prompt even when CanPress is false, so a native leaf gets none here.
	public IPressable.Tooltip? GetTooltip( IPressable.Event e ) => CanPress( e ) ? Prompt( Player.FindLocalPlayer() ) : null;

	/// <summary>The Use prompt for what <paramref name="player"/> aims at, or null off the fitting.</summary>
	public IPressable.Tooltip? Prompt( Player player ) => CircuitInteract.Door( Aim( player ),
		MapInstaller != Guid.Empty ? Connection.Local?.Id == MapInstaller : Owner is null || Owner == Connection.Local );

	public bool Press( IPressable.Event e )
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !e.Source.IsValid() || e.Source.GameObject.Root != player.GameObject.Root ) return false;
		var key = Aim( player );
		if ( key == -2 ) return false;
		if ( key == -1 || key == -3 ) Submit( key, 0 );
		else
		{
			CircuitKeypadFace.Press( this, key );
			var entry = digits.Tap( key, MapInstaller != Guid.Empty ? Connection.Local?.Id == MapInstaller : Owner is null || Owner == Connection.Local, Time.NowDouble );
			if ( entry >= 0 ) Submit( key, entry );
		}
		return true;
	}

	[Rpc.Host]
	public void Submit( int key, int entry )
	{
		CircuitDoorAccess.Hooks().Press( new CircuitDoorPress { Device = this, Caller = Rpc.Caller, Key = key, Entry = entry } );
	}

	// Map leaves are never removable objects. Only the fitter may request the
	// exact attachment they aimed at. Trace once per press across all devices.
	public CircuitFittingRemover Remover { get; set; }

	public static RemoverTool EquippedRemover( Player player )
	{
		if ( !player.IsValid() || !player.Active || player.Health < 1 || player.IsDriving ||
			player.GetComponent<PlayerCarry>()?.IsCarrying == true ) return null;
		var gun = player.GetComponent<PlayerInventory>()?.ActiveWeapon as Toolgun;
		if ( !gun.IsValid() || !gun.Active || gun.Owner != player ) return null;
		return gun.GetCurrentMode() as RemoverTool;
	}

	static void CheckRemove()
	{
		if ( !Input.Pressed( "attack1" ) || CircuitDoorInstall.Hooks().LastRemove == Time.NowDouble ) return;
		CircuitDoorInstall.Hooks().LastRemove = Time.NowDouble;
		var tool = EquippedRemover( Player.FindLocalPlayer() );
		if ( !tool.IsValid() || !tool.Active ) return;
		var point = tool.TraceSelect();
		if ( !point.IsValid() || point.IsPlayer ) return;
		var root = CircuitDoorApi.Resolve( point.GameObject );
		var fitting = CircuitNativeDoor.Fitting( root );
		if ( fitting.IsValid() && fitting.Active && fitting.MapInstaller == Connection.Local.Id )
			fitting.RequestRemoval( root );
	}

	[Rpc.Host]
	public void RequestRemoval( GameObject leaf )
	{
		if ( MapInstaller != Guid.Empty && Rpc.Caller?.Id == MapInstaller )
			Remover?.Remove( Rpc.Caller, leaf );
	}

	protected override void OnUpdate()
	{
		if ( MapInstaller != Guid.Empty && Connection.Local?.Id == MapInstaller ) CheckRemove();
		if ( !Active || GameObject.IsDestroyed ) return;
		var fitting = CircuitDoorHardware.Update( this, Hardware, District );
		if ( fitting is null || Hardware != "keypad" || !Scene.Camera.IsValid() || Connection.Local is null )
		{
			if ( !showingKeys ) return;
			showingKeys = false;
			keypadViewer = null;
			digits.Clear();
			CircuitKeypadFace.Release( this );
			fitting?.SyncKeys();
			return;
		}
		showingKeys = true;
		var front = CircuitDoorMount.Pose( GameObject, Hardware );
		var back = Vector3.Dot( Scene.Camera.WorldPosition - front.Position, front.Rotation.Forward ) < 0;
		var viewer = Player.FindLocalPlayer();
		if ( keypadViewer != viewer || back != BackDetailed ) digits.Clear();
		keypadViewer = viewer;
		BackDetailed = back;
		var face = KeypadFace( BackDetailed );
		var key = face.Position.Distance( Scene.Camera.WorldPosition ) <= 192f ? TraceAim( viewer, true ) : -2;
		digits.Refresh( key != -2, Time.NowDouble );
		CircuitKeypadFace.UpdateFace( this, key < 0 ? -1 : key, digits.Display( Time.NowDouble ), face );
		fitting.SyncKeys();
	}

	public void Reply( Connection viewer, int result )
	{
		if ( !Networking.IsHost || viewer is null ) return;
		if ( viewer == Connection.Local ) CircuitKeypadInput.Confirm( Hardware == "keypad" ? digits : null, result );
		else using ( Rpc.FilterInclude( viewer ) ) ShowResult( result );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowResult( int result ) => CircuitKeypadInput.Confirm( Hardware == "keypad" ? digits : null, result );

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
		keypadViewer = null;
		digits.Clear();
		if ( Networking.IsHost ) CircuitDoorAccess.Hooks().Release( this );
		held = 0;
		denied = 0;
		picked = hacked = 0;
		base.OnDisabled();
	}
}

/// <summary>Local Use routing only. The host verifies the leaf and fitting again.</summary>
public sealed class CircuitDoorPressTarget : Component, Component.IPressable
{
	public CircuitDoorDevice Device { get; set; }

	public bool CanPress( IPressable.Event e ) => Device.IsValid() && Device.Active &&
		CircuitNativeDoor.Has( Device.GameObject ) && Device.Aim( Player.FindLocalPlayer() ) != -2;
	public bool Press( IPressable.Event e ) => CanPress( e ) && Device.Press( e );
	public IPressable.Tooltip? GetTooltip( IPressable.Event e ) => CanPress( e ) ? Device.Prompt( Player.FindLocalPlayer() ) : null;
	public bool Pressing( IPressable.Event e ) => false;
	public void Release( IPressable.Event e ) { }
}
