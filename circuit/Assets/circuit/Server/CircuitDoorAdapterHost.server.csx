var doors = new CircuitDoorAdapterHost();
CircuitDoorApi.Host().Supported = doors.Supported;
CircuitDoorApi.Host().Allowed = doors.Allowed;
CircuitDoorApi.Host().Open = doors.Open;
CircuitDoorApi.Host().Locked = doors.Locked;
CircuitDoorApi.Host().Act = doors.Act;
CircuitDoorApi.Host().Detach = doors.Detach;

/// <summary>One host dispatch path for physical controls, Wire and tool admission.</summary>
public sealed class CircuitDoorAdapterHost
{
	bool busy;

	CircuitDoorAdapter External( GameObject root )
	{
		var game = CircuitDoorApi.Hooks();
		return game.Supported?.Invoke( root ) == true ? game : null;
	}

	bool Local( GameObject root )
	{
		if ( root.IsProxy || CircuitDoorApi.Body( root ) is null ) return false;
		var component = root.GetComponent<CircuitComponent>( true );
		return !component.IsValid() || component is CircuitDoorDevice;
	}

	public bool Supported( GameObject root )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return false;
		var game = External( root );
		if ( game is null ) return Local( root );
		return game.Allowed is not null && game.Open is not null && game.Locked is not null && game.Act is not null;
	}

	public bool Open( GameObject root )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return false;
		var game = External( root );
		if ( game is not null ) return game.Open?.Invoke( root ) ?? false;
		return (root.GetComponent<CircuitDoorMotion>( true )?.Turn ?? 0) != 0;
	}

	public bool Locked( GameObject root )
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
			if ( game.Open is null || game.Locked is null || game.Act is null ||
				game.Allowed?.Invoke( root, caller, action ) != true ) return false;
		}
		else if ( !Local( root ) || !CircuitDoorTarget.OwnedBy( root, caller.Id ) ||
			!OwnableExtensions.HasAccess( root, caller ) ) return false;

		var motion = root.GetComponent<CircuitDoorMotion>( true );
		var locked = game is null ? motion.IsValid() && motion.Secured : game.Locked( root );
		if ( action == "unlock" ) return locked;
		if ( locked ) return false;
		var open = game is null ? motion.IsValid() && motion.Turn != 0 : game.Open( root );
		if ( action == "use" ) return true;
		if ( action == "close" ) return open;
		return !open;
	}

	public bool Allowed( GameObject root, Connection caller, string action )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || caller is null || caller.Id == Guid.Empty ) return false;
		return Permit( root, caller, action, External( root ) );
	}

	public bool Act( GameObject root, Connection caller, string action )
	{
		if ( busy || !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || caller is null ||
			caller.Id == Guid.Empty || action == "install" ) return false;
		busy = true;
		try
		{
			var game = External( root );
			if ( !Permit( root, caller, action, game ) ) return false;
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

	bool Apply( GameObject root, Connection caller, string action )
	{
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		var turn = motion.IsValid() ? motion.Turn : 0;
		var locking = action == "lock" || action == "unlock";
		var pose = root.WorldTransform;
		if ( !locking )
		{
			var device = root.GetComponent<CircuitDoorDevice>( true );
			var side = device.IsValid() && device.Side < 0 ? -1 : 1;
			var delta = action == "close" ? -turn : action == "pull" ? -side : side;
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
		if ( locking ) motion.Secured = action == "lock";
		else
		{
			root.WorldTransform = pose;
			motion.Turn = turn;
		}
		return true;
	}

	public bool Detach( GameObject root )
	{
		if ( busy || !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) ) return false;
		var game = External( root );
		if ( game is not null ) return game.Open?.Invoke( root ) == false && (game.Detach?.Invoke( root ) ?? true);
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		if ( !motion.IsValid() ) return true;
		if ( motion.Turn != 0 ) return false;
		motion.Destroy();
		if ( root.Network.Active ) root.Network.Refresh();
		return true;
	}
}
