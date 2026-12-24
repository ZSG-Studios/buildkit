var doors = CircuitDoorAdapterHost.State();
CircuitDoorApi.Host().Host = doors;

/// <summary>One host dispatch path for physical controls, Wire and tool admission.</summary>
public sealed class CircuitDoorAdapterHost : CircuitDoorHostApi
{
	static readonly CircuitDoorAdapterHost state = new();
	public static CircuitDoorAdapterHost State() => state;
	bool busy;

	CircuitDoorAdapter External( GameObject root )
	{
		var game = CircuitDoorApi.Hooks();
		if ( game.Supported?.Invoke( root ) == true ) return game;
		return CircuitNativeDoor.Has( root ) ? CircuitNativeDoor.Adapter() : null;
	}

	bool Local( GameObject root )
	{
		if ( root != root.Root || root.IsProxy || CircuitNativeDoor.Has( root ) ) return false;
		var component = root.GetComponent<CircuitComponent>( true );
		return component.IsValid()
			? component is CircuitDoorDevice && CircuitDoorApi.Body( root ) is not null
			: CircuitDoorApi.SandboxPanel( root );
	}

	public override bool Supported( GameObject root )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return false;
		var game = External( root );
		if ( game is null ) return Local( root );
		if ( game == CircuitNativeDoor.Adapter() ) return game.Supported?.Invoke( root ) == true;
		if ( CircuitNativeDoor.Has( root ) && !CircuitNativeDoor.Supported( root ) ) return false;
		return game.Allowed is not null && game.Open is not null && game.Locked is not null && game.Act is not null;
	}

	public override bool Open( GameObject root )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return false;
		var game = External( root );
		if ( game is not null ) return game.Open?.Invoke( root ) ?? false;
		return (root.GetComponent<CircuitDoorMotion>( true )?.Turn ?? 0) != 0;
	}

	public override bool Locked( GameObject root )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return true;
		var game = External( root );
		if ( game is not null ) return game.Locked?.Invoke( root ) ?? true;
		return !Local( root ) || (root.GetComponent<CircuitDoorMotion>( true )?.Secured ?? false);
	}

	bool Permit( GameObject root, Connection caller, string action, CircuitDoorAdapter game )
	{
		if ( action != "install" && action != "use" && action != "open" && action != "close" &&
			action != "push" && action != "pull" && action != "lock" && action != "unlock" ) return false;
		if ( game is not null )
		{
			if ( game != CircuitNativeDoor.Adapter() && CircuitNativeDoor.Has( root ) &&
				(!CircuitNativeDoor.Supported( root ) || !CircuitNativeDoor.CheckLinks( root )) ) return false;
			if ( game.Open is null || game.Locked is null || game.Act is null ||
				game.Allowed?.Invoke( root, caller, action ) != true ) return false;
		}
		else if ( !Local( root ) || !CircuitDoorTarget.OwnedBy( root, caller.Id ) ||
			!OwnableExtensions.HasAccess( root, caller ) ) return false;

		var motion = root.GetComponent<CircuitDoorMotion>( true );
		var locked = game is null ? motion.IsValid() && motion.Secured : game.Locked( root );
		if ( action == "unlock" ) return locked || ((game is null || game == CircuitNativeDoor.Adapter()) &&
			CircuitNativeDoor.Fitting( root )?.RelockPending == true);
		if ( locked ) return false;
		if ( action == "install" && game == CircuitNativeDoor.Adapter() ) return CircuitNativeDoor.CanFit( root );
		var open = game is null ? motion.IsValid() && motion.Turn != 0 : game.Open( root );
		if ( action == "lock" && open && (game is null || game == CircuitNativeDoor.Adapter()) )
		{
			var fitting = CircuitNativeDoor.Fitting( root );
			return LocalFitting( fitting ) && Controller( fitting ) == caller;
		}
		if ( game is null && !open && (action == "use" || action == "open" || action == "push" || action == "pull") &&
			Expired( root.GetComponent<CircuitDoorDevice>( true ) ) ) return false;
		if ( action == "use" ) return true;
		if ( action == "close" ) return open;
		return !open;
	}

	public override bool Allowed( GameObject root, Connection caller, string action )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || caller is null || caller.Id == Guid.Empty ) return false;
		return Permit( root, caller, action, External( root ) );
	}

	public override bool Act( GameObject root, Connection caller, string action )
		=> Perform( root, caller, action, null );

	public override bool Pick( GameObject root, Connection caller, bool commit )
	{
		if ( busy || !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || caller is null || caller.Id == Guid.Empty ) return false;
		var door = root.GetComponent<CircuitDoorDevice>( true );
		var owner = door.IsValid() ? door.Owner : null;
		// Only another player's fitted door: map doors and doors a game claims keep their own rules.
		// Sandbox's Prop Protection refuses through HasAccess; Safeguard answers through its own function.
		bool Fits() => LocalFitting( door ) && !CircuitNativeDoor.Has( root ) && door.Owner == owner &&
			External( root ) is null && (door.Hardware == "key" || door.Hardware == "smart" || door.Hardware == "keypad") &&
			(!door.AutomaticLock || CircuitDoorInstall.ValidSeconds( door.UnlockSeconds )) &&
			CircuitDoorTarget.OwnedBy( root, owner.Id ) && OwnableExtensions.HasAccess( root, caller ) && Locked( root );
		if ( owner is null || owner == caller || !Fits() ) return false;
		busy = true;
		try
		{
			var guard = Game.Scripting.Globals.Get<System.Func<Connection, GameObject, bool>>( "buildkit.safeguard.v1.pick", null );
			if ( (guard is not null && !guard( caller, root )) || !Fits() ) return false;
			if ( !commit ) return true;
			var automatic = door.AutomaticLock;
			var seconds = door.UnlockSeconds;
			if ( !Apply( root, caller, "unlock" ) ) return false;
			// An automatic lock locks itself again for its owner, as after a PIN.
			if ( automatic )
			{
				door.UnlockUntil = Time.NowDouble + seconds;
				door.RelockPending = true;
			}
			return true;
		}
		finally { busy = false; }
	}

	// Receipt release and rollback must never switch to a game handler or queue a future lock.
	internal bool SetFittingLock( CircuitDoorDevice device, Connection caller, bool locked )
		=> device.IsValid() && Perform( device.GameObject, caller, locked ? "lock" : "unlock", device );

	bool Perform( GameObject root, Connection caller, string action, CircuitDoorDevice expected )
	{
		if ( busy || !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || caller is null ||
			caller.Id == Guid.Empty || action == "install" ) return false;
		busy = true;
		try
		{
			var game = External( root );
			if ( expected is not null && game == CircuitDoorApi.Hooks() ) return false;
			if ( game != CircuitDoorApi.Hooks() && (action == "lock" || action == "unlock") )
			{
				var plain = CircuitNativeDoor.Fitting( root );
				if ( plain.IsValid() && plain.Hardware == "handle" ) return false;
			}
			if ( !Permit( root, caller, action, game ) ) return false;
			if ( expected is not null && (!LocalFitting( expected ) || Controller( expected ) != caller ||
				Open( root ) || External( root ) != game || (action == "unlock" && !expected.HoldsLock( caller ))) )
				return false;
			if ( action == "lock" && (game is null || game == CircuitNativeDoor.Adapter()) && Open( root ) )
			{
				var fitting = CircuitNativeDoor.Fitting( root );
				if ( !LocalFitting( fitting ) || Controller( fitting ) != caller || Locked( root ) ) return false;
				fitting.UnlockUntil = 0;
				fitting.AutomaticLock = false;
				fitting.ManualLockPending = true;
				fitting.RelockPending = true;
				return true;
			}
			if ( action == "use" )
			{
				var open = game is null ? (root.GetComponent<CircuitDoorMotion>( true )?.Turn ?? 0) != 0 : game.Open( root );
				action = open ? "close" : "open";
				if ( !Permit( root, caller, action, game ) ) return false;
			}
			if ( game is not null ) return game.Act( root, caller, action );
			return Apply( root, caller, action );
		}
		finally
		{
			busy = false;
		}
	}

	// Physical use of a fitted stock panel is public. Never grant editing, wiring or lock control.
	internal bool TryPress( GameObject root, Connection caller, string action )
	{
		if ( busy || !CircuitNativeDoor.LivePlayer( caller ) || !CircuitDoorApi.ValidRoot( root ) ||
			External( root ) is not null || !Local( root ) || !CircuitDoorApi.SandboxPanel( root ) ) return false;
		var device = root.GetComponent<CircuitDoorDevice>();
		if ( !device.IsValid() || !device.Active || device.Owner is null || device.Owner == caller ||
			!CircuitDoorTarget.OwnedBy( root, device.Owner.Id ) ) return false;
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		if ( motion.IsValid() && motion.Secured ) return false;
		var open = motion.IsValid() && motion.Turn != 0;
		if ( !open && Expired( device ) ) return false;
		if ( action == "use" ) action = open ? "close" : "open";
		if ( open ? action != "close" : action != "open" && action != "push" && action != "pull" ) return false;
		busy = true;
		try { return Apply( root, caller, action ); }
		finally { busy = false; }
	}

	static Connection Controller( CircuitDoorDevice door )
		=> door.MapInstaller == Guid.Empty ? door.Owner : Connection.Find( door.MapInstaller );

	bool LocalFitting( CircuitDoorDevice door )
	{
		if ( !Networking.IsHost || !door.IsValid() || !door.Active || door.CatalogId != "control.door" ) return false;
		var root = door.GameObject;
		if ( !CircuitDoorApi.ValidRoot( root ) || External( root ) == CircuitDoorApi.Hooks() ||
			CircuitNativeDoor.Fitting( root ) != door ) return false;
		if ( CircuitNativeDoor.Has( root ) )
			return door.MapInstaller == Guid.Empty ? door.Owner is not null : door.Owner is null;
		return door.MapInstaller == Guid.Empty && Local( root ) && CircuitDoorApi.SandboxPanel( root );
	}

	public bool CanConfigure( CircuitDoorDevice door, Connection caller )
	{
		if ( !Networking.IsHost || caller is null || !door.IsValid() || !door.Active || !CircuitDoorInstall.Valid( door.Hardware ) ) return false;
		var root = door.GameObject;
		if ( External( root ) == CircuitDoorApi.Hooks() ) return Allowed( root, caller, "install" );
		return LocalFitting( door ) && Controller( door ) == caller &&
			Allowed( root, caller, Locked( root ) ? "unlock" : "install" ) &&
			LocalFitting( door ) && Controller( door ) == caller;
	}

	// The physical handler has checked the PIN or explicit grant. A reader never moves a leaf.
	public bool GrantAccess( CircuitDoorDevice door, Connection caller )
	{
		if ( busy || !CircuitNativeDoor.LivePlayer( caller ) || !LocalFitting( door ) ) return false;
		var root = door.GameObject;
		var owner = Controller( door );
		var hardware = door.Hardware;
		var seconds = door.UnlockSeconds;
		if ( owner is null || (hardware != "keypad" && hardware != "smart") ||
			(hardware == "smart" && caller != owner) || !CircuitDoorInstall.ValidSeconds( seconds ) || Open( root ) ) return false;
		if ( !Locked( root ) ) return !Expired( door ) && CanConfigure( door, owner );
		if ( !door.AutomaticLock || !CanConfigure( door, owner ) || !door.AutomaticLock ||
			door.Hardware != hardware || door.UnlockSeconds != seconds || !CircuitNativeDoor.LivePlayer( caller ) ||
			Open( root ) || !LocalFitting( door ) || Controller( door ) != owner || !Act( root, owner, "unlock" ) ) return false;
		door.UnlockUntil = Time.NowDouble + seconds;
		door.RelockPending = true;
		return true;
	}

	static bool Expired( CircuitDoorDevice door )
		=> door.IsValid() && door.RelockPending && door.UnlockUntil != 0 && !(Time.NowDouble < door.UnlockUntil);

	internal bool Arm( CircuitDoorDevice door, Connection caller )
	{
		if ( !LocalFitting( door ) || caller is null || Controller( door ) != caller ) return false;
		var root = door.GameObject;
		// A plain handle has no lock to arm.
		if ( door.Hardware == "handle" ) return true;
		if ( Open( root ) )
		{
			if ( !CircuitNativeDoor.CanFit( root ) || !Allowed( root, caller, "install" ) ) return false;
			door.UnlockUntil = 0;
			door.RelockPending = true;
			return true;
		}
		if ( !Allowed( root, caller, "lock" ) || !LocalFitting( door ) || Controller( door ) != caller ||
			!Act( root, caller, "lock" ) ) return false;
		door.UnlockUntil = 0;
		door.AutomaticLock = true;
		door.RelockPending = false;
		return true;
	}

	public void Relock( CircuitDoorDevice door )
	{
		if ( !Networking.IsHost || !door.IsValid() || !door.RelockPending || busy ) return;
		var root = door.GameObject;
		// Native Use can open either leaf without going through Act. Check both
		// endpoints before the timer, including motion that outlasts the deadline.
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		if ( CircuitNativeDoor.Has( root ) ? CircuitNativeDoor.Open( root ) : motion.IsValid() && motion.Turn != 0 )
		{
			door.UnlockUntil = 0;
			return;
		}
		if ( door.UnlockUntil != 0 && !Expired( door ) ) return;
		door.UnlockUntil = 0;
		if ( !LocalFitting( door ) || Locked( root ) )
		{
			door.ManualLockPending = false;
			door.RelockPending = false;
			return;
		}
		// Recheck the controller and both leaves through the normal lock path.
		// Only an automatic relock may grant future PIN access.
		var caller = Controller( door );
		var success = door.ManualLockPending ? Act( root, caller, "lock" ) : Arm( door, caller );
		if ( success ) door.Report( true );
		else
		{
			door.ManualLockPending = false;
			door.RelockPending = false;
		}
	}

	bool Apply( GameObject root, Connection caller, string action )
	{
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		var turn = motion.IsValid() ? motion.Turn : 0;
		var locking = action == "lock" || action == "unlock";
		var pose = root.WorldTransform;
		if ( !locking )
		{
			var delta = action == "close" ? -turn : action == "pull" ? -1 : 1;
			var proposed = CircuitDoorMotionHost.Swing( root, caller, delta );
			if ( proposed is null ) return false;
			pose = proposed.Pose;
			turn += delta;
		}
		if ( !motion.IsValid() )
		{
			motion = root.AddComponent<CircuitDoorMotion>();
			if ( root.Network.Active ) root.Network.Refresh( motion );
		}
		if ( locking )
		{
			motion.Secured = action == "lock";
			var device = root.GetComponent<CircuitDoorDevice>( true );
			if ( device.IsValid() )
			{
				device.UnlockUntil = 0;
				device.ManualLockPending = false;
				device.RelockPending = false;
				device.RecordLock( motion.Secured ? caller : null, motion.Secured ? motion : null, null );
			}
		}
		else
		{
			root.WorldTransform = pose;
			motion.Turn = turn;
			var fitting = root.GetComponent<CircuitDoorDevice>( true );
			if ( fitting.IsValid() && turn != 0 ) fitting.UnlockUntil = 0;
		}
		return true;
	}

	public override bool Detach( GameObject root )
	{
		if ( busy || !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return false;
		var game = External( root );
		if ( game == CircuitNativeDoor.Adapter() ) return CircuitNativeDoor.CanFit( root ) && game.Detach( root );
		if ( game is not null ) return game.Open?.Invoke( root ) == false && (game.Detach?.Invoke( root ) ?? true);
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		if ( !motion.IsValid() ) return true;
		if ( motion.Turn != 0 ) return false;
		motion.Destroy();
		if ( root.Network.Active ) root.Network.Refresh();
		return true;
	}
}
