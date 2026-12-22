/// <summary>Exercise targeting on an isolated ledger and restore the live host's grant duration synchronously.</summary>
public static class SafeguardUtilitiesTests
{
	public static string Run()
	{
		var actor = Connection.Local;
		if ( !Networking.IsHost || !SafeguardGrants.Online( actor ) || Connection.All.Count() != 1 )
			return "Safeguard Utilities requires a disposable solo host.";
		var check = new SafeguardCheck();
		var scene = Game.ActiveScene;
		var holder = scene.CreateObject( true );
		var root = scene.CreateObject( true );
		var other = scene.CreateObject( true );
		try
		{
			var host = holder.AddComponent<SafeguardHost>();
			if ( !host.TrackSpawn( root, actor ) || host.Owner( root ) != actor ) return "Utilities ownership setup";
			Requests( check, root.Id, actor.Id );
			check.True( host.ShareTarget( actor, root ) == root && host.ShareTarget( actor, other ) == null &&
				host.ShareTarget( null, root ) == null, "only a live owner can select a tracked root" );
			root.Parent = other;
			check.True( host.ShareTarget( actor, root ) == null, "reparenting invalidates the selection" );
			root.Parent = null;
			check.True( host.ShareTarget( actor, root ) == root && host.MarkPaid( root ) &&
				host.ShareTarget( actor, root ) == null, "paid builds stay unavailable even to a host owner" );
		}
		finally
		{
			if ( root.IsValid() && !root.IsDestroyed ) root.DestroyImmediate();
			if ( other.IsValid() && !other.IsDestroyed ) other.DestroyImmediate();
			if ( holder.IsValid() && !holder.IsDestroyed ) holder.DestroyImmediate();
		}
		Policy( check, actor );
		return check.Result();
	}

	static bool Has( string reply, string row ) => reply != null && reply.Length <= 16384 && reply.Split( '\n' ).Contains( row );

	static void Policy( SafeguardCheck check, Connection actor )
	{
		var host = SafeguardHost.For( Game.ActiveScene );
		var empty = Guid.Empty;
		var seconds = host.Seconds;
		var limit = host.Limit;
		var enabled = host.Physics.Rules.Enabled;
		var lag = host.Physics.Rules.LagAction;
		try
		{
			var read = SafeguardUtilities.Handle( actor, "read", empty, empty, "", 0 );
			check.True( Permissions.Has( actor, Permissions.Admin ) && Has( read, "admin=1" ) &&
				Has( read, "result=ok" ) && Has( read, "Seconds=" + seconds ) && Has( read, "Limit=" + limit ),
				"solo host receives exact administrative settings" );
			var denied = SafeguardUtilities.Handle( null, "rule", empty, empty, "Seconds", seconds == 1 ? 2 : 1 );
			check.True( Has( denied, "admin=0" ) && Has( denied, "result=denied" ) &&
				!denied.Contains( "Seconds=" ) && host.Seconds == seconds, "unauthenticated request cannot change or read rules" );
			check.True( Has( SafeguardUtilities.Handle( actor, "trust", empty, actor.Id, "locks", 1 ), "result=denied" ) &&
				Has( SafeguardUtilities.Handle( actor, "clear", empty, actor.Id, "", 0 ), "result=denied" ),
				"no self grants or clearing another subject" );
			var absent = Guid.NewGuid();
			check.True( Has( SafeguardUtilities.Handle( actor, "prop", Guid.NewGuid(), absent, "locks", 1 ), "result=missing" ) &&
				Has( SafeguardUtilities.Handle( actor, "trust", empty, absent, "collisions", 1 ), "result=missing" ),
				"stale target and disconnected recipient refuse" );
			check.True( Has( SafeguardUtilities.Handle( actor, "rule", empty, empty, "Seconds", 1 ), "result=ok" ) &&
				host.Seconds == 1 && Has( SafeguardUtilities.Handle( actor, "rule", empty, empty, "Seconds", 86400 ), "Seconds=86400" ) &&
				host.Seconds == 86400, "both inclusive duration endpoints apply" );
			CheckDenied( check, actor, "Seconds", 0 );
			CheckDenied( check, actor, "Seconds", 86401 );
			CheckDenied( check, actor, "Limit", -1 );
			CheckDenied( check, actor, "Limit", 65 );
			CheckDenied( check, actor, "Enabled", 2 );
			CheckDenied( check, actor, "LagAction", -1 );
			CheckDenied( check, actor, "UnknownRule", 1 );
			check.True( host.Seconds == 86400 && host.Limit == limit && host.Physics.Rules.Enabled == enabled &&
				host.Physics.Rules.LagAction == lag, "invalid writes leave rules unchanged" );
		}
		finally
		{
			host.Seconds = seconds;
			host.Limit = limit;
			host.Physics.Rules.Enabled = enabled;
			host.Physics.Rules.LagAction = lag;
		}
	}

	static void CheckDenied( SafeguardCheck check, Connection actor, string key, int value )
	{
		check.True( Has( SafeguardUtilities.Handle( actor, "rule", Guid.Empty, Guid.Empty, key, value ), "result=denied" ),
			"reject " + key + " " + value );
	}

	static void Requests( SafeguardCheck check, Guid root, Guid actor )
	{
		var empty = Guid.Empty;
		check.True( SafeguardMenu.Valid( "read", empty, empty, "", 0 ) &&
			SafeguardMenu.Valid( "clear", empty, empty, "", 0 ), "read and clear require no subject" );
		check.True( !SafeguardMenu.Valid( "clear", empty, actor, "", 0 ) &&
			!SafeguardMenu.Valid( "read", root, empty, "", 0 ) &&
			!SafeguardMenu.Valid( "admin", empty, empty, "", 0 ), "no alternate caller or arbitrary command" );
		check.True( SafeguardMenu.Valid( "prop", root, actor, "locks", 1 ) &&
			SafeguardMenu.Valid( "trust", empty, actor, "collisions", 0 ), "grant and revoke shapes" );
		check.True( SafeguardMenu.Valid( "prop", root, actor, "keypad", 1 ) &&
			SafeguardMenu.Valid( "trust", empty, actor, "keypad", 0 ) &&
			!SafeguardMenu.Valid( "trust", root, actor, "keypad", 1 ) &&
			!SafeguardMenu.Valid( "prop", root, actor, "keypad", 2 ), "Keypad scopes and values" );
		check.True( !SafeguardMenu.Valid( "prop", empty, actor, "locks", 1 ) &&
			!SafeguardMenu.Valid( "prop", root, empty, "locks", 1 ) &&
			!SafeguardMenu.Valid( "trust", root, actor, "collisions", 1 ) &&
			!SafeguardMenu.Valid( "trust", empty, empty, "locks", 1 ), "no missing or surplus targets" );
		check.True( !SafeguardMenu.Valid( "prop", root, actor, "edit", 1 ) &&
			!SafeguardMenu.Valid( "trust", empty, actor, "delete", 0 ) &&
			!SafeguardMenu.Valid( "prop", root, actor, "locks", 2 ) &&
			!SafeguardMenu.Valid( "trust", empty, actor, "locks", -1 ), "only narrow boolean actions" );
		check.True( SafeguardMenu.Valid( "rule", empty, empty, "Seconds", 300 ) &&
			!SafeguardMenu.Valid( "rule", root, empty, "Seconds", 300 ) &&
			!SafeguardMenu.Valid( "rule", empty, actor, "Seconds", 300 ) &&
			!SafeguardMenu.Valid( "rule", empty, empty, "", 300 ) &&
			!SafeguardMenu.Valid( "rule", empty, empty, "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNO", 300 ),
			"rule has no subject and a bounded nonempty key" );
	}
}
