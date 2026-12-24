new CircuitDoorKeys().Publish();

/// <summary>The host weapon verifies the hit and reach. Only zero permits a non-Circuit fallback;
/// 1 is done and 2 is already as asked.</summary>
public sealed class CircuitDoorKeys
{
	bool busy;

	public void Publish()
	{
		System.Func<GameObject, Connection, bool, int> keys = ( GameObject hit, Connection caller, bool locked ) => Apply( hit, caller, locked );
		Game.Scripting.Globals.Set( "buildkit.circuit.v1.keys", keys );
	}

	static CircuitDoorDevice Fitting( GameObject hit )
	{
		var trigger = hit.GetComponent<CircuitDoorPressTarget>( true );
		if ( trigger.IsValid() ) return trigger.Device;
		var leaf = CircuitDoorApi.Resolve( hit );
		return CircuitNativeDoor.Fitting( leaf );
	}

	static bool Current( GameObject hit, CircuitDoorDevice door, GameObject root, Connection caller,
		Player player, Connection owner, Guid installer, string hardware, bool claimed )
	{
		if ( !hit.IsValid() || hit.IsDestroyed || !hit.Active || !CircuitDoorApi.ValidRoot( root ) ||
			root.IsProxy || (CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true) != claimed ||
			Fitting( hit ) != door || !door.IsValid() || !door.Active || door.GameObject != root ||
			root.GetComponent<CircuitDoorDevice>( true ) != door || door.CatalogId != "control.door" ||
			door.Hardware != hardware || door.Owner != owner || door.MapInstaller != installer ||
			!CircuitNativeDoor.LivePlayer( caller ) || Player.FindForConnection( caller ) != player ) return false;
		if ( installer != Guid.Empty )
			return owner is null && installer == caller.Id && !claimed && CircuitNativeDoor.LocalMap( root, caller );
		// With no map installer or Sandbox owner, only the claiming game can authorize use.
		if ( owner is null ) return claimed;
		return owner == caller && OwnableExtensions.HasAccess( root, caller );
	}

	// A local lock request may be accepted before both leaves reach their stops.
	// The public Locked output continues to describe the physical latch only.
	static bool Accepted( GameObject root, CircuitDoorDevice door, bool locked, bool claimed )
	{
		var latched = CircuitDoorApi.Locked( root );
		if ( claimed ) return latched == locked;
		if ( !door.IsValid() || door.UnlockUntil != 0 ) return false;
		if ( locked && !latched ) return door.ManualLockPending && door.RelockPending && CircuitDoorApi.Open( root );
		return latched == locked && !door.RelockPending && !door.ManualLockPending;
	}

	public int Apply( GameObject hit, Connection caller, bool locked )
	{
		if ( busy || !Networking.IsHost || !hit.IsValid() || hit.IsDestroyed || !hit.Active ||
			hit.Scene != Game.ActiveScene || !CircuitNativeDoor.LivePlayer( caller ) ) return -1;
		busy = true;
		try
		{
			var player = Player.FindForConnection( caller );
			var door = Fitting( hit );
			if ( !door.IsValid() )
			{
				var leaf = CircuitDoorApi.Resolve( hit );
				if ( hit.GetComponent<CircuitDoorPressTarget>( true ).IsValid() ) return -1;
				if ( CircuitNativeDoor.Has( leaf ) )
				{
					var peer = CircuitNativeDoor.Partner( leaf );
					if ( !CircuitNativeDoor.CheckLinks( leaf ) || leaf.GetComponent<CircuitDoorDevice>( true ).IsValid() ||
						(peer.IsValid() && peer.GetComponent<CircuitDoorDevice>( true ).IsValid()) ) return -1;
				}
				return 0;
			}
			var root = door.GameObject;
			var owner = door.Owner;
			var installer = door.MapInstaller;
			var hardware = door.Hardware;
			// A plain handle has no lock: refused like any door Keys cannot turn, with no native fallback.
			if ( hardware == "handle" || !CircuitDoorInstall.Valid( hardware ) || !CircuitDoorApi.Supported( root ) ) return -1;
			var game = CircuitDoorApi.Hooks();
			var supports = game.Supported;
			var authority = game.Allowed;
			var execute = game.Act;
			var claimed = supports?.Invoke( root ) == true;
			if ( claimed && (authority is null || execute is null || game.Supported != supports) ) return -1;
			var native = root.GetComponent<Sandbox.Mapping.Door>( true );
			var stamp = CircuitDoorExtension.Stamp( root );
			var action = locked ? "lock" : "unlock";
			// Explicit unlock can cancel a temporary release even while the leaf is open.
			var already = CircuitDoorApi.Locked( root ) == locked && (locked || claimed || !door.RelockPending);
			// Allowed refuses an action the lock is already in, so permission is then asked for the way back.
			var ask = already ? (locked ? "unlock" : "lock") : action;
			if ( stamp is null || !Current( hit, door, root, caller, player, owner, installer, hardware, claimed ) ||
				!CircuitDoorApi.Allowed( root, caller, ask ) ||
				CircuitDoorExtension.Stamp( root ) != stamp ||
				!Current( hit, door, root, caller, player, owner, installer, hardware, claimed ) ||
				(claimed && (game.Supported != supports || game.Allowed != authority || game.Act != execute)) ) return -1;
			if ( already ) return 2;

			// A first lock can create the local motion component, changing the stamp.
			if ( !CircuitDoorApi.Act( root, caller, action ) || !CircuitDoorApi.Supported( root ) ||
				!Accepted( root, door, locked, claimed ) ||
				!Current( hit, door, root, caller, player, owner, installer, hardware, claimed ) ||
				(claimed && (game.Supported != supports || game.Allowed != authority || game.Act != execute)) ||
				root.GetComponent<Sandbox.Mapping.Door>( true ) != native ) return -1;
			door.Report( true );
			return 1;
		}
		catch { return -1; }
		finally { busy = false; }
	}
}
