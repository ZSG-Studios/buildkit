/// <summary>The caller comes exclusively from the transport's host RPC context.</summary>
public static class SafeguardUtilities
{
	public static string Handle( Connection caller, string op, Guid target, Guid recipient, string key, int value )
	{
		if ( !Networking.IsHost || !SafeguardGrants.Online( caller ) ||
			!SafeguardMenu.Valid( op, target, recipient, key, value ) ) return SafeguardMenu.Denied;
		try
		{
			var sharing = SafeguardGameItems.Allows( "sharing" );
			var admin = SafeguardGameItems.Allows( "server" ) && Permissions.Has( caller, Permissions.Admin );
			if ( !sharing && !admin ) return SafeguardMenu.Denied;
			if ( op == "rule" && !admin ) return SafeguardMenu.Denied;
			if ( op != "read" && op != "rule" && !sharing ) return SafeguardMenu.Denied;
			var host = SafeguardHost.For( Game.ActiveScene );
			if ( !host.IsValid() || !host.Active ) return SafeguardMenu.Denied;
			GameObject root = sharing ? Resolve( host, caller ) : null;
			var result = Apply( host, caller, root, op, target, recipient, key, value );
			var lines = new List<string>();
			lines.Add( admin ? "admin=1" : "admin=0" );
			lines.Add( root.IsValid() ? $"target={root.Id:D}" : "target=" );
			lines.Add( "result=" + result );
			if ( sharing ) host.AppendGrants( caller, root, lines );
			if ( admin ) SafeguardAdminRules.AppendRules( host, lines );
			var reply = string.Join( "\n", lines );
			if ( reply.Length <= SafeguardMenu.MaxReply ) return reply;
			return Compact( lines );
		}
		catch ( Exception ) { return SafeguardMenu.Denied; }
	}

	// At the 64-recipient cap both scopes may have all three actions.
	// Reuse adjacent scope and recipient prefixes to stay within the original wire limit.
	static string Compact( List<string> lines )
	{
		var previous = "";
		for ( var i = 0; i < lines.Count; i++ )
		{
			var row = lines[i];
			var end = row.LastIndexOf( '.' );
			if ( end < 0 ) { previous = ""; continue; }
			var prefix = row.Substring( 0, end + 1 );
			if ( prefix == previous ) lines[i] = "+" + row.Substring( end + 1 );
			previous = prefix;
		}
		var reply = string.Join( "\n", lines );
		return reply.Length <= SafeguardMenu.MaxReply ? reply : SafeguardMenu.Busy;
	}

	static GameObject Resolve( SafeguardHost host, Connection caller )
	{
		var player = Player.FindForConnection( caller );
		if ( !player.IsValid() || !player.Active || player.Scene != host.Scene || player.Network.Owner != caller ||
			player.GameObject.IsDestroyed || player.Health <= 0 ) return null;
		var ray = player.EyeTransform.ForwardRay;
		var end = ray.Project( 512f );
		if ( !ray.Position.IsFinite || !end.IsFinite ) return null;
		var hit = host.Scene.Trace.Ray( ray.Position, end ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !hit.Hit || hit.StartedSolid || !hit.GameObject.IsValid() || !hit.HitPosition.IsFinite ||
			ray.Position.Distance( hit.HitPosition ) > 512f ) return null;
		return host.ShareTarget( caller, hit.GameObject );
	}

	static string Apply( SafeguardHost host, Connection caller, GameObject root, string op,
		Guid target, Guid recipient, string key, int value )
	{
		if ( !SafeguardGrants.Online( caller ) || !Networking.IsHost ) return "denied";
		if ( op == "read" || op == "clear" )
		{
			if ( op == "clear" ) host.RevokeAll( caller );
			return "ok";
		}
		if ( op == "rule" )
		{
			if ( !Permissions.Has( caller, Permissions.Admin ) ) return "denied";
			return SafeguardAdminRules.SetRule( host, key, value ) ? "ok" : "denied";
		}
		if ( caller.Id == recipient ) return "denied";
		if ( op == "prop" && (!root.IsValid() || target == Guid.Empty || target != root.Id) ) return "missing";
		var peer = Connection.Find( recipient );
		if ( !SafeguardGrants.Online( peer ) || peer.Id != recipient ) return "missing";
		var action = key == "locks" ? SafeguardAction.AxisLocks :
			key == "keypad" ? SafeguardAction.Keypad : SafeguardAction.Collisions;
		var changed = op == "prop" ? host.SetGrant( caller, root, peer, action, value == 1 )
			: host.Trust( caller, peer, action, value == 1 );
		return changed ? "ok" : "denied";
	}
}
