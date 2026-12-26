var doorAccess = new CircuitDoorAccessServer();
CircuitDoorAccess.Hooks().Host = doorAccess;

/// <summary>Only the host keeps a PIN. The door API still authorizes every action.</summary>
public sealed class CircuitDoorAccessServer : CircuitDoorAccessApi
{
	readonly Dictionary<Component, CircuitKeypadSession> sessions = new();

	public override void Forget( Component device ) => sessions.Remove( device );

	bool Current( CircuitDoorDevice door, CircuitKeypadSession session )
		=> sessions.TryGetValue( door, out var current ) && current == session;

	public override void Tick( CircuitDoorDevice door )
	{
		if ( !Networking.IsHost || !door.IsValid() || !door.Active || !door.RelockPending ||
			door.GameObject.IsDestroyed || door.CatalogId != "control.door" ) return;
		CircuitDoorAdapterHost.State().Relock( door );
	}

	public override void Submit( CircuitDoorPress request )
	{
		if ( !Networking.IsHost || request?.Device is not CircuitDoorDevice door || !door.IsValid() ||
			!door.Active || door.CatalogId != "control.door" || door.GameObject.IsDestroyed ) return;
		var caller = request.Caller;
		var press = CircuitHost.Hooks().Press;
		if ( caller is null || caller.Id == Guid.Empty || CircuitHost.Hooks().Host is null || !press( door, caller ) ) return;
		var pawn = CircuitChipSystem.PlayerObject( caller );
		if ( !pawn.IsValid() || (request.Key < -1 && request.Key != -3) || door.Aim( pawn.GetComponent<Player>() ) != request.Key ) return;
		var root = door.GameObject;
		if ( !CircuitDoorApi.Supported( root ) )
		{
			door.Report( false );
			return;
		}
		// A map fitting never owns the leaf. Validate the live player and
		// unclaimed map hierarchy before using a PIN session.
		if ( door.Owner is null && CircuitNativeDoor.Has( root ) &&
			CircuitDoorApi.Hooks().Supported?.Invoke( root ) != true && !CircuitNativeDoor.LocalMap( root, caller ) ) return;
		// Setting or clearing a PIN is the owner's business; every other press is a use the Filter narrows.
		var setup = door.Hardware == "keypad" &&
			(CircuitKeypad.ActionFor( request.Key ) == CircuitKeypad.Configure || CircuitKeypad.ActionFor( request.Key ) == CircuitKeypad.Reset);
		if ( !setup && !door.Admit( caller ) )
		{
			door.Report( false );
			door.Reply( caller, -1 );
			return;
		}
		if ( request.Key == -3 )
		{
			if ( door.Hardware != "smart" || request.Entry != 0 ) return;
			var claimed = CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;
			var authorized = door.MapInstaller != Guid.Empty
				? !claimed && door.MapInstaller == caller.Id && door.Owner is null
				: door.Owner == caller;
			var accepted = authorized && Grant( door, caller, claimed );
			if ( !door.IsValid() || !door.Active ) return;
			door.Report( accepted );
			door.Reply( caller, accepted ? 1 : -1 );
			return;
		}
		if ( door.Hardware == "keypad" )
		{
			// Only a locked lever requests automatic approval. A second press moves the door.
			if ( request.Key == -1 )
			{
				if ( request.Entry != 0 ) return;
				if ( !CircuitDoorApi.Locked( root ) )
				{
					door.Report( Perform( root, caller, "use" ) );
					return;
				}
			}
			Pad( door, caller, request.Key, request.Entry );
			return;
		}
		if ( request.Key != -1 || request.Entry != 0 ) return;
		var alternate = caller.Down( "Duck" );
		// Duck + Use cancels a queued manual lock. An automatic relock is
		// still eligible for an explicit lock request. Never override game policy.
		var pending = alternate && door.ManualLockPending && door.RelockPending &&
			CircuitDoorApi.Hooks().Supported?.Invoke( root ) != true;
		var action = Verb( door.Hardware, alternate, CircuitDoorApi.Open( root ), CircuitDoorApi.Locked( root ) || pending );
		if ( action == "" || ((action == "lock" || action == "unlock") && ((door.Owner is not null && door.Owner != caller) || (door.MapInstaller != Guid.Empty && door.MapInstaller != caller.Id))) )
		{
			door.Report( false );
			return;
		}
		door.Report( Perform( root, caller, action ) );
	}

	public static string Verb( string hardware, bool alternate, bool open, bool locked )
	{
		if ( hardware == "bare" ) return open ? "close" : alternate ? "pull" : "push";
		if ( hardware != "handle" && hardware != "key" && hardware != "smart" ) return "";
		if ( alternate && hardware != "handle" ) return locked ? "unlock" : "lock";
		if ( hardware == "smart" ) return "use";
		return open ? "close" : "open";
	}

	static bool Perform( GameObject root, Connection caller, string action )
	{
		if ( !CircuitNativeDoor.Has( root ) && root.GetComponent<CircuitDoorDevice>()?.Owner != caller &&
			CircuitDoorApi.Hooks().Supported?.Invoke( root ) != true )
			return CircuitDoorAdapterHost.State().TryPress( root, caller, action );
		return CircuitDoorApi.Allowed( root, caller, action ) && CircuitDoorApi.Act( root, caller, action );
	}

	// Credentials release the latch only. The handle is a separate, physical action.
	static bool Grant( CircuitDoorDevice door, Connection caller, bool claimed )
	{
		var root = door.GameObject;
		if ( !claimed ) return CircuitDoorAdapterHost.State().GrantAccess( door, caller );
		var game = CircuitDoorApi.Hooks();
		var supports = game.Supported;
		var allowed = game.Allowed;
		var act = game.Act;
		return supports?.Invoke( root ) == true && CircuitDoorApi.Allowed( root, caller, "unlock" ) &&
			game.Supported == supports && game.Allowed == allowed && game.Act == act &&
			supports( root ) && door.IsValid() && door.Active && root.GetComponent<CircuitDoorDevice>() == door &&
			CircuitDoorApi.Act( root, caller, "unlock" );
	}

	void Pad( CircuitDoorDevice door, Connection caller, int key, int entry )
	{
		var action = key == -1 ? CircuitKeypad.Enter : CircuitKeypad.ActionFor( key );
		if ( action < 0 ) return;
		var root = door.GameObject;
		var owner = door.Owner;
		var installer = door.MapInstaller;
		var claimed = CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;
		var local = !claimed && (CircuitNativeDoor.Has( root ) || CircuitDoorApi.SandboxPanel( root ));
		var wired = CircuitPinWire.Read( door );
		if ( action == CircuitKeypad.Configure || action == CircuitKeypad.Reset )
		{
			if ( (installer != Guid.Empty && installer != caller.Id) || (owner is not null && owner != caller) ||
				!(local ? CircuitDoorAdapterHost.State().CanConfigure( door, caller ) : CircuitDoorApi.Allowed( root, caller, "install" )) ||
				!SamePad( door, root, owner, installer, claimed ) )
			{
				if ( door.IsValid() ) door.Report( false );
				return;
			}
			if ( wired is not null )
			{
				door.Reply( caller, CircuitKeypadInput.WiredPin );
				return;
			}
			if ( action == CircuitKeypad.Reset && entry == 0 ) Forget( door );
			else if ( action == CircuitKeypad.Configure && CircuitKeypadSession.Valid( entry ) )
				sessions[door] = new CircuitKeypadSession( caller.Id, entry );
			else return;
			door.Report( true );
			door.Reply( caller, action == CircuitKeypad.Reset ? 3 : 2 );
			return;
		}
		if ( !sessions.TryGetValue( door, out var session ) && wired is not null )
		{
			var keeper = installer != Guid.Empty ? installer : owner?.Id ?? Guid.Empty;
			if ( keeper != Guid.Empty ) sessions[door] = session = new CircuitKeypadSession( keeper, 0 );
		}
		if ( session is not null ) session.Wired = wired;
		if ( session is null || (wired is null && !session.Usable) ||
			(local && owner is null && installer == Guid.Empty) ||
			(door.MapInstaller != Guid.Empty && door.MapInstaller != session.Owner) ||
			(door.Owner is not null && door.Owner.Id != session.Owner) )
		{
			Forget( door );
			door.Report( false );
			door.Reply( caller, -1 );
			return;
		}
		// Only a lock acquired by this fitting can be released with a PIN.
		// A deliberate Keys or Wire lock stays under explicit unlock control.
		if ( local && CircuitDoorApi.Locked( root ) && !door.AutomaticLock )
		{
			door.Report( false );
			door.Reply( caller, -1 );
			return;
		}
		var automatic = entry == 0;
		if ( automatic )
		{
			var approved = installer != Guid.Empty ? installer == caller.Id : CircuitKeypadAccess.Allows( caller, root );
			if ( !SamePad( door, root, owner, installer, claimed ) || !Current( door, session ) ) return;
			if ( !approved || (wired == 0 && caller.Id != session.Owner) || (key == -1 && CircuitDoorApi.Open( root )) )
			{
				door.Report( false );
				door.Reply( caller, -1 );
				return;
			}
		}
		var result = !automatic ? session.Attempt( entry, Time.NowDouble ) :
			wired == 0 ? session.AttemptOwner( Time.NowDouble ) : session.AttemptAuthorized( Time.NowDouble );
		if ( result == 0 ) return;
		var allowed = false;
		if ( result > 0 && SamePad( door, root, owner, installer, claimed ) && Current( door, session ) )
		{
			if ( !automatic || installer != Guid.Empty || owner == caller ||
				(CircuitKeypadAccess.Allows( caller, root ) && SamePad( door, root, owner, installer, claimed ) && Current( door, session )) )
				allowed = Grant( door, caller, claimed );
		}
		if ( !door.IsValid() || !door.Active ) return;
		door.Report( allowed );
		door.Reply( caller, allowed ? 1 : -1 );
	}

	static bool SamePad( CircuitDoorDevice door, GameObject root, Connection owner, Guid installer, bool claimed )
	{
		return root.IsValid() && (CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true) == claimed &&
			door.IsValid() && door.Active && !root.IsDestroyed && door.GameObject == root &&
			root.GetComponent<CircuitDoorDevice>( true ) == door && door.Hardware == "keypad" &&
			door.Owner == owner && door.MapInstaller == installer;
	}
}
