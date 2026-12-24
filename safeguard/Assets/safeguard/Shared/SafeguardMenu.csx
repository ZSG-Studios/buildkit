/// <summary>Only the authenticated caller can request or receive their own snapshot.</summary>
public static class SafeguardMenu
{
	static readonly SafeguardMenuState state = new();
	static readonly SafeguardMenuHooks hooks = new();
	internal static SafeguardMenuHooks Hooks() => hooks;
	internal const int MaxReply = 16384;
	internal const string Busy = "admin=0\ntarget=\nresult=busy";
	internal const string Denied = "admin=0\ntarget=\nresult=denied";

	// Do not synchronize with a new session while retiring the previous scene.
	internal static void Release( Scene ending ) => state.Release( ending );

	public static SafeguardMenuState State()
	{
		state.SyncSession();
		return state;
	}

	public static bool Valid( string op, Guid target, Guid recipient, string key, int value )
	{
		if ( op == null || op.Length > 5 || key == null || key.Length > 40 ) return false;
		var empty = target == Guid.Empty && recipient == Guid.Empty;
		if ( op == "read" || op == "clear" ) return empty && key.Length == 0 && value == 0;
		if ( op == "rule" ) return empty && key.Length > 0;
		if ( op != "prop" && op != "trust" ) return false;
		return (target != Guid.Empty) == (op == "prop") && recipient != Guid.Empty &&
			(key == "locks" || key == "collisions" || key == "keypad") && (value == 0 || value == 1);
	}

	public static void Request( string op, Guid target, Guid recipient, string key, int value )
	{
		if ( !Valid( op, target, recipient, key, value ) || Connection.Local == null )
		{
			State().Accept( Denied );
			return;
		}
		if ( Networking.IsHost ) Dispatch( Connection.Local, op, target, recipient, key, value );
		else Submit( op, target, recipient, key, value );
	}

	[Rpc.Host]
	static void Submit( string op, Guid target, Guid recipient, string key, int value )
	{
		Dispatch( Rpc.Caller, op, target, recipient, key, value );
	}

	static void Dispatch( Connection actor, string op, Guid target, Guid recipient, string key, int value )
	{
		if ( !Networking.IsHost || actor == null || actor.Id == Guid.Empty || Connection.Find( actor.Id ) != actor ) return;
		var id = actor.Id;
		string wire;
		try
		{
			wire = hooks.Host == null ? Denied : hooks.Host.Handle( actor, new SafeguardRequest
			{
				Op = op, Target = target, Recipient = recipient, Key = key, Value = value
			} );
		}
		catch ( System.Exception ) { wire = Denied; }
		if ( wire == null || actor.Id != id || Connection.Find( id ) != actor ) return;
		if ( wire.Length == 0 || wire.Length > MaxReply ) wire = Denied;
		if ( actor == Connection.Local ) State().Accept( wire );
		else if ( !actor.IsHost )
		{
			using ( Rpc.FilterInclude( actor ) ) Receive( id, wire );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void Receive( Guid recipient, string wire )
	{
		if ( Networking.IsHost || Connection.Local == null || Connection.Local.Id != recipient ||
			string.IsNullOrEmpty( wire ) || wire.Length > MaxReply ) return;
		State().Accept( wire );
	}
}
