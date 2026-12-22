/// <summary>Optional host game policy for native map leaves. Claims require explicit consent and dispatch.</summary>
public sealed class AccessMapPolicy
{
	static readonly AccessMapPolicy instance = new();
	public static AccessMapPolicy State() => instance;
	public System.Func<GameObject, bool> Supported { get; set; }
	public System.Func<GameObject, Connection, string, bool> Allowed { get; set; }
	public System.Func<GameObject, Connection, string, bool> Act { get; set; }
	public static bool Claimed( GameObject root ) => instance.Supported?.Invoke( root ) == true;
}

/// <summary>Native map leaves only. A trace can hit a child collider under a shared map root.</summary>
public static class AccessMappedDoor
{
	public static GameObject Resolve( GameObject hit, bool fitted = false )
	{
		if ( !hit.IsValid() || hit.Scene != Game.ActiveScene || !hit.Active ) return null;
		GameObject leaf = null;
		for ( var go = hit; go.IsValid() && go != hit.Scene; go = go.Parent )
		{
			if ( go.IsDestroyed || go.Tags.Has( "player" ) ) return null;
			if ( !go.GetComponent<Sandbox.Mapping.Door>( true ).IsValid() ) continue;
			foreach ( var door in go.Components.GetAll<Sandbox.Mapping.Door>( FindMode.EverythingInSelf ) )
			{
				if ( leaf.IsValid() || !door.Active || !door.IsUsable || (door.LinkedDoor is not null && (!fitted || !door.LinkedDoor.IsValid() ||
					door.LinkedDoor == door || door.LinkedDoor.LinkedDoor != door || !door.LinkedDoor.Active || !door.LinkedDoor.IsUsable)) ) return null;
				leaf = go;
			}
		}
		return leaf;
	}

	public static bool Locked( GameObject root, bool fitted = false )
	{
		if ( !root.IsValid() || Resolve( root, fitted ) != root ) return false;
		var door = root.GetComponent<Sandbox.Mapping.Door>();
		return door.IsValid() && door.IsLocked && door.State == Sandbox.Mapping.Door.DoorState.Closed &&
			(door.LinkedDoor is null || (door.LinkedDoor.IsLocked && door.LinkedDoor.State == Sandbox.Mapping.Door.DoorState.Closed));
	}

	static bool Eligible( GameObject root, GameObject actor, Connection caller )
	{
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || !actor.IsValid() ||
			actor.IsDestroyed || !actor.Active || actor.Scene != Game.ActiveScene || !Locked( root ) ) return false;
		var player = actor.GetComponent<Player>();
		if ( !player.IsValid() || !player.Active || player.Network.Owner != caller ||
			Player.FindForConnection( caller ) != player ) return false;
		for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
		{
			var owned = go.GetComponent<Ownable>( true );
			if ( go.IsProxy || (owned.IsValid() && owned.Owner != caller) ||
				(go.Network.Owner is not null && go.Network.Owner != caller) ) return false;
		}
		return true;
	}

	/// <summary>Only at admission and completion. The timer separately tracks the exact leaf component.</summary>
	public static bool Allowed( GameObject root, GameObject actor ) => Check( root, actor, false );

	/// <summary>The access host authorizes the timed action and rechecks the caller's aim and reach.</summary>
	public static bool Unlock( GameObject root, GameObject actor ) => Check( root, actor, true );

	static bool Check( GameObject root, GameObject actor, bool commit )
	{
		if ( !Networking.IsHost || !actor.IsValid() || !AccessGameItems.Allows( "lockpick" ) ) return false;
		var itemsRevision = AccessGameItems.Revision();
		var caller = actor.Network.Owner;
		if ( !Eligible( root, actor, caller ) ) return false;
		var door = root.GetComponent<Sandbox.Mapping.Door>();
		var game = AccessMapPolicy.State();
		var claimed = false;
		try
		{
			claimed = game.Supported?.Invoke( root ) == true;
			if ( claimed )
			{
				if ( game.Allowed?.Invoke( root, caller, "unlock" ) != true || game.Act is null ) return false;
			}
			else if ( !caller.IsHost || caller != Connection.Local ) return false;
		}
		catch { return false; }

		// A permission callback can change ownership or replace a component on the same leaf.
		if ( !door.IsValid() || !Eligible( root, actor, caller ) || root.GetComponent<Sandbox.Mapping.Door>() != door ) return false;
		// A one-way pair may only name this leaf from the other side.
		foreach ( var other in root.Scene.GetAllComponents<Sandbox.Mapping.Door>() )
			if ( other.IsValid() && other.LinkedDoor == door ) return false;
		if ( itemsRevision != AccessGameItems.Revision() || !AccessGameItems.Allows( "lockpick" ) ) return false;
		if ( !commit ) return true;
		if ( claimed )
		{
			// A claim owns execution too. Never repair a failed or ineffective game action.
			try
			{
				if ( game.Act?.Invoke( root, caller, "unlock" ) != true ) return false;
			}
			catch { return false; }
		}
		else door.IsLocked = false;

		return root.IsValid() && door.IsValid() && Resolve( root ) == root &&
			root.GetComponent<Sandbox.Mapping.Door>() == door && !door.IsLocked;
	}
}
