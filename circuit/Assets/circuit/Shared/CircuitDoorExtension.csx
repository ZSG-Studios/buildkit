/// <summary>Optional host integration for fitted locks. The consumer owns aim, reach and timing.</summary>
public static class CircuitDoorExtension
{
	/// <summary>Return the exact installed component so a timed action can detect replacement.</summary>
	public static Component Resolve( GameObject hit )
	{
		if ( !hit.IsValid() || hit.IsDestroyed || !hit.Active || hit.Tags.Has( "player" ) ) return null;
		var door = hit.GetComponentInParent<CircuitDoorDevice>( true );
		if ( !door.IsValid() || !door.Active || door.CatalogId != "control.door" ) return null;
		var root = door.GameObject;
		return CircuitDoorApi.ValidRoot( root ) && hit.Root == root ? door : null;
	}

	static bool Matches( CircuitDoorDevice door, bool electronic ) =>
		door.IsValid() && (electronic ? door.Hardware == "smart" || door.Hardware == "keypad" : door.Hardware == "key");

	/// <summary>The consumer compares this alongside the exact device identity across the hold.</summary>
	public static string Stamp( GameObject root )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || root.IsProxy ||
			root.Scene != Game.ActiveScene ) return null;
		var door = Resolve( root ) as CircuitDoorDevice;
		if ( !Matches( door, true ) && !Matches( door, false ) ) return null;
		try
		{
			var claimed = CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;
			if ( !door.IsValid() || Resolve( root ) != door ) return null;
			var motion = root.GetComponent<CircuitDoorMotion>( true );
			return door.Hardware + ":" + (motion.IsValid() ? motion.Id : Guid.Empty).ToString( "N" ) +
				(claimed ? ":game" : ":local");
		}
		catch { return null; }
	}

	public static bool Locked( GameObject root, bool electronic )
	{
		if ( !Networking.IsHost || !CircuitDoorApi.ValidRoot( root ) || root.IsProxy ||
			root.Scene != Game.ActiveScene ) return false;
		var door = Resolve( root ) as CircuitDoorDevice;
		if ( !Matches( door, electronic ) ) return false;
		try
		{
			return CircuitDoorApi.Supported( root ) && CircuitDoorApi.Locked( root ) &&
				Resolve( root ) == door && Matches( door, electronic );
		}
		catch { return false; }
	}

	public static bool Allowed( GameObject root, GameObject actor, bool electronic ) =>
		Check( root, actor, electronic, false );

	public static bool Unlock( GameObject root, GameObject actor, bool electronic ) =>
		Check( root, actor, electronic, true );

	static bool Check( GameObject root, GameObject actor, bool electronic, bool commit )
	{
		if ( !Networking.IsHost || !actor.IsValid() || actor.IsDestroyed || !actor.Active ||
			actor.Scene != Game.ActiveScene || !CircuitDoorApi.ValidRoot( root ) || root.IsProxy ||
			root.Scene != actor.Scene ) return false;
		var player = actor.GetComponent<Player>();
		if ( !player.IsValid() || !player.Active ) return false;
		var caller = player.Network.Owner;
		var door = Resolve( root ) as CircuitDoorDevice;
		if ( caller is null || caller.Id == Guid.Empty || Player.FindForConnection( caller ) != player ||
			!Matches( door, electronic ) || door.Owner != caller || !OwnableExtensions.HasAccess( root, caller ) ) return false;
		var kind = door.Hardware;
		var stamp = Stamp( root );
		if ( stamp is null ) return false;
		try
		{
			if ( !Locked( root, electronic ) || !CircuitDoorApi.Allowed( root, caller, "unlock" ) ||
				Stamp( root ) != stamp ||
				!door.IsValid() || Resolve( root ) != door || door.Hardware != kind || door.Owner != caller ||
				!player.IsValid() || !player.Active || player.Network.Owner != caller || root.IsProxy ) return false;
			if ( !commit ) return true;
			if ( !CircuitDoorApi.Act( root, caller, "unlock" ) || !CircuitDoorApi.Supported( root ) ||
				CircuitDoorApi.Locked( root ) || !door.IsValid() || Resolve( root ) != door ||
				door.Hardware != kind || door.Owner != caller ) return false;
			door.Report( true );
			return true;
		}
		catch { return false; }
	}
}
