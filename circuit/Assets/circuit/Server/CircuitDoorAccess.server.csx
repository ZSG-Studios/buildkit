var doorAccess = new CircuitDoorAccessServer();
CircuitDoorAccess.Hooks().Submit = doorAccess.Submit;
CircuitDoorAccess.Hooks().Forget = doorAccess.Forget;

/// <summary>Only the host keeps a PIN. The door API still authorizes every action.</summary>
public sealed class CircuitDoorAccessServer
{
	readonly Dictionary<Component, CircuitKeypadSession> sessions = new();

	public void Forget( Component device ) => sessions.Remove( device );

	public void Submit( CircuitDoorPress request )
	{
		if ( !Networking.IsHost || request?.Device is not CircuitDoorDevice door || !door.IsValid() ||
			!door.Active || door.CatalogId != "control.door" || door.GameObject.IsDestroyed ) return;
		var caller = request.Caller;
		var press = CircuitHost.Hooks().Press;
		if ( caller is null || caller.Id == Guid.Empty || press is null || !press( door, caller ) ) return;
		var pawn = CircuitChipSystem.PlayerObject( caller );
		if ( !pawn.IsValid() || request.Key < -1 || door.Aim( pawn.GetComponent<Player>() ) != request.Key ) return;
		var root = door.GameObject;
		if ( !CircuitDoorApi.Supported( root ) )
		{
			door.Report( false );
			return;
		}
		if ( door.Hardware == "keypad" )
		{
			Pad( door, caller, request.Key, request.Entry );
			return;
		}
		if ( request.Key != -1 || request.Entry != 0 ) return;
		var alternate = caller.Down( "Duck" );
		var action = Verb( door.Hardware, alternate, CircuitDoorApi.Open( root ), CircuitDoorApi.Locked( root ) );
		if ( action == "" || ((action == "lock" || action == "unlock") && door.Owner is not null && door.Owner != caller) )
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
		return CircuitDoorApi.Allowed( root, caller, action ) && CircuitDoorApi.Act( root, caller, action );
	}

	void Pad( CircuitDoorDevice door, Connection caller, int key, int entry )
	{
		var action = CircuitKeypad.ActionFor( key );
		if ( action < 0 ) return;
		var root = door.GameObject;
		if ( action == CircuitKeypad.Configure || action == CircuitKeypad.Reset )
		{
			if ( (door.Owner is not null && door.Owner != caller) || !CircuitDoorApi.Allowed( root, caller, "install" ) )
			{
				door.Report( false );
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
		if ( !sessions.TryGetValue( door, out var session ) || (door.Owner is not null && door.Owner.Id != session.Owner) )
		{
			Forget( door );
			door.Report( false );
			door.Reply( caller, -1 );
			return;
		}
		var result = session.Attempt( entry, Time.NowDouble );
		if ( result == 0 ) return;
		var allowed = result > 0 && Perform( root, caller, "use" );
		door.Report( allowed );
		door.Reply( caller, allowed ? 1 : -1 );
	}
}
