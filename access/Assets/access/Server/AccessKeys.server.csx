AccessKeyHooks.State().Host = new AccessKeyAdapter();

/// <summary>One stateless object that answers for the host side.</summary>
public sealed class AccessKeyAdapter : AccessKeyApi
{
	static readonly AccessKeysServer server = new();
	public override bool Turn( BaseSandboxWeapon weapon, Connection caller, bool locking ) => server.Turn( weapon, caller, locking );
	public override bool Already() => server.Already;
}

/// <summary>The weapon requests a direction only. The host determines the caller's first hit.</summary>
public sealed class AccessKeysServer
{
	const double Cooldown = 0.3;
	readonly AccessRate turns = new();
	bool busy;
	/// <summary>The last Turn was refused only because the door was already as asked.</summary>
	public bool Already { get; private set; }

	public bool Turn( BaseSandboxWeapon weapon, Connection caller, bool locking )
	{
		// First, so an earlier turn's answer is never read for this one.
		Already = false;
		if ( busy || !Networking.IsHost || caller is null || caller.Id == Guid.Empty ) return false;
		busy = true;
		try
		{
			var revision = AccessGameItems.Revision();
			var player = Player.FindForConnection( caller );
			if ( !Ready( weapon, player, caller, locking ) ||
				!turns.TryUse( caller.Id, Time.NowDouble / Cooldown, 1 ) ) return false;
			var hit = Aim( player );
			if ( !hit.IsValid() ) return false;

			// A fitting owns its entire decision. Only zero permits the native path.
			var provider = Game.Scripting.Globals.Get<System.Func<GameObject, Connection, bool, int>>( "buildkit.circuit.v1.keys", null );
			if ( provider is not null )
			{
				var result = provider( hit, caller, locking );
				// 2: the caller may use this lock and it is already as asked.
				Already = result == 2;
				if ( result != 0 ) return result == 1;
			}
			var root = AccessMappedDoor.Resolve( hit );
			if ( !root.IsValid() || AccessDoorBridge.State().Resolve( hit ) is not null ) return false;
			var door = root.GetComponent<Sandbox.Mapping.Door>();
			if ( !Closed( door ) ) return false;
			var owner = root.GetComponent<Ownable>( true );
			var policy = AccessMapPolicy.State();
			var host = policy.Host;
			var supports = policy.Supported;
			var allowed = policy.Allowed;
			var act = policy.Act;
			var action = locking ? "lock" : "unlock";
			var claimed = policy.Supports( root );
			if ( claimed )
			{
				if ( !policy.CanAct || !policy.Permits( root, caller, action ) ) return false;
			}
			else if ( !owner.IsValid() || !owner.Active || owner.Owner != caller ) return false;

			// Recheck after callbacks. An enclosing game claim must never become a local write.
			if ( !root.IsValid() || !hit.IsValid() || AccessDoorBridge.State().Resolve( hit ) is not null ||
				policy.Supports( root ) != claimed ) return false;
			for ( var go = hit; go.IsValid() && go != hit.Scene; go = go.Parent )
			{
				if ( go != root && policy.Supports( go ) ) return false;
				if ( go.IsProxy || (go.Network.Owner is not null && go.Network.Owner != caller) ) return false;
				foreach ( var owned in go.Components.GetAll<Ownable>( FindMode.EverythingInSelf ) )
					if ( !owned.Active || owned.Owner != caller ) return false;
			}
			if ( policy.Host != host || policy.Supported != supports || policy.Allowed != allowed || policy.Act != act ||
				!Ready( weapon, player, caller, locking ) || Aim( player ) != hit || AccessMappedDoor.Resolve( hit ) != root ||
				!Closed( door ) || root.GetComponent<Sandbox.Mapping.Door>() != door ||
				root.GetComponent<Ownable>( true ) != owner || (!claimed && (!owner.IsValid() || owner.Owner != caller)) ||
				!OwnableExtensions.HasAccess( hit, caller ) || !OwnableExtensions.HasAccess( root, caller ) ||
				AccessGameItems.Revision() != revision ) return false;
			foreach ( var other in root.Scene.GetAllComponents<Sandbox.Mapping.Door>() )
				if ( other.IsValid() && other.LinkedDoor == door ) return false;

			// Only now, so a stranger learns nothing about the lock.
			if ( door.IsLocked == locking )
			{
				Already = true;
				return false;
			}

			if ( claimed )
			{
				if ( !policy.Perform( root, caller, action ) ) return false;
			}
			else door.IsLocked = locking;
			return root.IsValid() && door.IsValid() && root.GetComponent<Sandbox.Mapping.Door>() == door &&
				AccessMappedDoor.Resolve( hit ) == root && door.IsLocked == locking;
		}
		catch { return false; }
		finally { busy = false; }
	}

	static bool Closed( Sandbox.Mapping.Door door ) =>
		door.IsValid() && door.Active && door.State == Sandbox.Mapping.Door.DoorState.Closed;

	static bool Ready( BaseSandboxWeapon weapon, Player player, Connection caller, bool locking )
	{
		if ( !AccessGameItems.Allows( "keys" ) || Connection.Find( caller.Id ) != caller ||
			!player.IsValid() || !player.Active || player.GameObject.IsDestroyed || player.Scene != Game.ActiveScene ||
			player.Network.Owner != caller || Player.FindForConnection( caller ) != player || !(player.Health > 0) ||
			weapon is not AccessKeysWeapon || !weapon.IsValid() || !weapon.Active || weapon.GameObject.IsDestroyed ||
			weapon.Scene != player.Scene || weapon.GetComponentInParent<Player>( true ) != player ||
			// Only the host player's buttons are current when the request is made: a guest's command carrying the
			// press is sent after Update, so it arrives behind the request.
			(caller == Connection.Local && (!caller.Down( locking ? "attack1" : "attack2" ) ||
				caller.Down( locking ? "attack2" : "attack1" ))) ||
			caller.Down( "reload" ) ) return false;
		var inventory = player.GetComponent<PlayerInventory>();
		return inventory.IsValid() && inventory.Active && inventory.Player == player && weapon.Inventory == inventory &&
			inventory.ActiveWeapon == weapon && inventory.Weapons.Contains( weapon );
	}

	static GameObject Aim( Player player )
	{
		var ray = player.EyeTransform.ForwardRay;
		var end = ray.Project( AccessServer.Reach );
		if ( !float.IsFinite( end.x ) || !float.IsFinite( end.y ) || !float.IsFinite( end.z ) ) return null;
		var hit = player.Scene.Trace.Ray( ray.Position, end ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !hit.Hit || hit.StartedSolid || !hit.GameObject.IsValid() || hit.GameObject.IsDestroyed ||
			!hit.GameObject.Active || !AccessServer.InReach( ray.Position, hit.HitPosition ) ) return null;
		return hit.Collider?.GameObject ?? hit.GameObject;
	}
}
