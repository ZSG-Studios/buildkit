/// <summary>Optional host integration for fitted locks. The consumer owns aim, reach and timing.</summary>
public static class CircuitDoorExtension
{
	/// <summary>Return the exact installed component so a timed action can detect replacement.</summary>
	public static Component Resolve( GameObject hit )
	{
		if ( !hit.IsValid() || hit.IsDestroyed || !hit.Active || hit.Tags.Has( "player" ) ) return null;
		var root = CircuitDoorApi.Resolve( hit );
		if ( !root.IsValid() ) return null;
		var door = root.GetComponent<CircuitDoorDevice>( true );
		if ( !door.IsValid() ) return null;
		// Keep an inactive or invalid fitting from becoming a bare native lock.
		if ( CircuitNativeDoor.Has( root ) ) return door;
		return door.Active && door.CatalogId == "control.door" ? door : null;
	}

	static bool Matches( CircuitDoorDevice door, bool electronic ) =>
		door.IsValid() && door.Active && door.CatalogId == "control.door" &&
		(electronic ? door.Hardware == "smart" || door.Hardware == "keypad" : door.Hardware == "key");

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
			var native = root.GetComponent<Sandbox.Mapping.Door>( true );
			var pairStamp = "";
			if ( native.IsValid() && !claimed )
			{
				if ( CircuitNativeDoor.Fitting( root ) != door || !CircuitNativeDoor.CheckLinks( root ) ) return null;
				var peer = CircuitNativeDoor.Partner( root );
				if ( peer.IsValid() ) pairStamp = ":pair:" + peer.Id.ToString( "N" ) + ":" +
					peer.GetComponent<Sandbox.Mapping.Door>( true ).Id.ToString( "N" );
			}
			return door.Hardware + pairStamp + ":" + (motion.IsValid() ? motion.Id : Guid.Empty).ToString( "N" ) +
				(native.IsValid() ? ":leaf:" + native.Id.ToString( "N" ) : "") +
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

	// Keep the same authority across callbacks. Only an unclaimed native map
	// leaf verified by the host adapter may have no owner.
	static bool Authorized( CircuitDoorDevice door, Connection caller, Connection owner )
	{
		if ( !door.IsValid() || door.Owner != owner ) return false;
		if ( owner is not null ) return owner == caller;
		return CircuitNativeDoor.Has( door.GameObject ) && CircuitNativeDoor.LocalMap( door.GameObject, caller );
	}

	// Another player's lock: it must still be the same owner's when the hold ends.
	static bool Unchanged( CircuitDoorDevice door, Connection caller, Connection owner, bool other ) =>
		other ? door.IsValid() && door.Owner == owner : Authorized( door, caller, owner );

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
			!Matches( door, electronic ) || !OwnableExtensions.HasAccess( root, caller ) ) return false;
		var owner = door.Owner;
		var other = owner is not null && owner != caller;
		if ( !Unchanged( door, caller, owner, other ) ) return false;
		var kind = door.Hardware;
		var stamp = Stamp( root );
		if ( stamp is null ) return false;
		try
		{
			if ( !Locked( root, electronic ) ||
				!(other ? CircuitDoorApi.Pick( root, caller, false ) : CircuitDoorApi.Allowed( root, caller, "unlock" )) ||
				Stamp( root ) != stamp ||
				!Unchanged( door, caller, owner, other ) || Resolve( root ) != door || door.Hardware != kind ||
				!player.IsValid() || !player.Active || player.Network.Owner != caller || root.IsProxy ) return false;
			if ( !commit ) return true;
			if ( !(other ? CircuitDoorApi.Pick( root, caller, true ) : CircuitDoorApi.Act( root, caller, "unlock" )) ||
				!CircuitDoorApi.Supported( root ) ||
				CircuitDoorApi.Locked( root ) || !door.IsValid() || Resolve( root ) != door ||
				door.Hardware != kind || !Unchanged( door, caller, owner, other ) ) return false;
			door.Report( true );
			door.ReportForced( actor, electronic );
			return true;
		}
		catch { return false; }
	}
}
