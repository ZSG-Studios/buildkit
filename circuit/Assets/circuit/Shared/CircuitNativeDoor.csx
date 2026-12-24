/// <summary>Local fallback for owned leaves and verified public map doors. A game claim always takes priority.</summary>
public static class CircuitNativeDoor
{
	static readonly CircuitDoorAdapter adapter = new();

	// Set on every call: a script reload drops stored callbacks, and nothing else would set them again.
	public static CircuitDoorAdapter Adapter()
	{
		adapter.Supported = root => Available( root );
		adapter.Allowed = (root, caller, action) => Allowed( root, caller, action );
		adapter.Act = (root, caller, action) => Act( root, caller, action );
		adapter.Open = root => Open( root );
		adapter.Locked = root => Locked( root );
		adapter.Detach = root => Detach( root );
		return adapter;
	}

	public static bool Has( GameObject root )
		=> root.IsValid() && root.GetComponent<Sandbox.Mapping.Door>( true ).IsValid();

	// Even an unusable door must stop hit resolution before a parent prop.
	public static GameObject Resolve( GameObject hit )
	{
		for ( var go = hit; go.IsValid() && go != hit.Scene; go = go.Parent )
			if ( Has( go ) ) return go;
		return null;
	}

	public static Model Body( GameObject root )
	{
		if ( !Has( root ) ) return null;
		var renderer = root.GetComponent<ModelRenderer>();
		return renderer.IsValid() && renderer.Active && renderer.Model is not null && !renderer.Model.IsError
			? renderer.Model : null;
	}

	// Never infer a pair from proximity, a common parent or a one-way link.
	public static GameObject Partner( GameObject root )
	{
		if ( !Has( root ) || root.IsDestroyed ) return null;
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		var other = door.LinkedDoor;
		if ( !other.IsValid() || other == door || other.LinkedDoor != door ) return null;
		var peer = other.GameObject;
		return peer.IsValid() && !peer.IsDestroyed && peer != root && peer.Scene == root.Scene &&
			peer.GetComponent<Sandbox.Mapping.Door>( true ) == other ? peer : null;
	}

	public static CircuitDoorDevice Fitting( GameObject root )
	{
		if ( !root.IsValid() || root.IsDestroyed ) return null;
		var own = root.GetComponent<CircuitDoorDevice>( true );
		var peer = Partner( root );
		if ( peer is null )
		{
			if ( Has( root ) && root.GetComponent<Sandbox.Mapping.Door>( true ).LinkedDoor is not null ) return null;
			return own.IsValid() && own.PairedLeaf is null ? own : null;
		}
		var other = peer.GetComponent<CircuitDoorDevice>( true );
		if ( own.IsValid() ) return !other.IsValid() && own.PairedLeaf == peer ? own : null;
		return other.IsValid() && other.PairedLeaf == root ? other : null;
	}

	static bool Unclaimed( GameObject root, GameObject peer )
	{
		var claim = CircuitDoorApi.Hooks().Supported;
		if ( claim is null ) return true;
		try
		{
			for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
				if ( claim( go ) ) return false;
			for ( var go = peer; go.IsValid() && go != peer.Scene; go = go.Parent )
				if ( claim( go ) ) return false;
			return CircuitDoorApi.Hooks().Supported == claim;
		}
		catch { return false; }
	}

	// Structural checks apply to claimed game doors too. Never treat a shared map root as a leaf.
	public static bool Supported( GameObject root )
	{
		if ( !Leaf( root ) ) return false;
		var peer = Partner( root );
		var device = root.GetComponent<CircuitDoorDevice>( true );
		if ( peer is null ) return root.GetComponent<Sandbox.Mapping.Door>( true ).LinkedDoor is null &&
			(!device.IsValid() || device.PairedLeaf is null);
		if ( !Leaf( peer ) || !Unclaimed( root, peer ) || Partner( root ) != peer ) return false;
		if ( Networking.IsHost && (root.IsProxy || peer.IsProxy) ) return false;
		var a = root.GetComponent<Ownable>( true );
		var b = peer.GetComponent<Ownable>( true );
		if ( a.IsValid() != b.IsValid() || (a.IsValid() && (!a.Active || !b.Active || a.Owner is null || a.Owner != b.Owner)) )
			return false;
		return (!device.IsValid() && !peer.GetComponent<CircuitDoorDevice>( true ).IsValid()) || Fitting( root ).IsValid();
	}

	static bool Leaf( GameObject root )
	{
		if ( !Has( root ) || root.IsDestroyed || !root.Active || root.Scene != Game.ActiveScene ) return false;
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		if ( !door.Active || !door.IsUsable ) return false;
		for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
		{
			if ( go.IsDestroyed || go.Tags.Has( "player" ) || go.GetComponent<Player>( true ).IsValid() ||
				(go != root && Has( go )) ) return false;
		}

		var fitted = false;
		foreach ( var item in root.GetComponentsInChildren<Component>( true, true ) )
		{
			if ( item == door ) continue;
			if ( item is CircuitDoorDevice device && device.GameObject == root && !fitted )
			{
				fitted = true;
				continue;
			}
			if ( item is CircuitComponent || item is CircuitDoorMotion || item is Component.IPressable ) return false;
		}
		return true;
	}

	public static bool CheckLinks( GameObject root )
	{
		if ( !Has( root ) ) return false;
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		var otherLeaf = door.LinkedDoor;
		if ( otherLeaf is not null && Partner( root ) is null ) return false;
		// A one-way link can exist before OnStart or after an edit.
		foreach ( var other in root.Scene.GetAllComponents<Sandbox.Mapping.Door>() )
			if ( other.IsValid() && other != door && other != otherLeaf &&
				(other.LinkedDoor == door || (otherLeaf is not null && other.LinkedDoor == otherLeaf)) ) return false;
		return true;
	}

	// MapInstance marks each top-level object loaded from the map NotSaved.
	// A plain child under the same container is not enough. Never infer ownership.
	public static bool LocalMap( GameObject root, Connection caller )
	{
		if ( !LivePlayer( caller ) || !Supported( root ) ) return false;
		var peer = Partner( root );
		return MapLeaf( root ) && OwnableExtensions.HasAccess( root, caller ) &&
			(peer is null || (MapLeaf( peer ) && OwnableExtensions.HasAccess( peer, caller ))) && Partner( root ) == peer;
	}

	public static bool LivePlayer( Connection caller )
	{
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || Connection.Find( caller.Id ) != caller ) return false;
		var player = Player.FindForConnection( caller );
		return player.IsValid() && player.Active && player.Health >= 1 && player.Scene == Game.ActiveScene &&
			!player.GameObject.IsDestroyed && player.Network.Owner == caller;
	}

	static bool MapLeaf( GameObject root )
	{
		if ( !Leaf( root ) ) return false;
		var claim = CircuitDoorApi.Hooks().Supported;
		if ( claim is not null )
		{
			var door = root.GetComponent<Sandbox.Mapping.Door>();
			try
			{
				for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
					if ( claim( go ) ) return false;
			}
			catch { return false; }
			if ( !door.IsValid() || !Leaf( root ) || root.GetComponent<Sandbox.Mapping.Door>() != door ||
				CircuitDoorApi.Hooks().Supported != claim ) return false;
		}
		var found = false;
		GameObject child = null;
		for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
		{
			if ( go.IsProxy || go.GetComponent<Ownable>( true ).IsValid() ||
				(go.Network.Owner is not null && !go.Network.Owner.IsHost) ) return false;
			var map = go.GetComponent<MapInstance>( true );
			if ( map.IsValid() )
			{
				if ( found || !child.IsValid() || !map.Active || !map.IsLoaded || string.IsNullOrWhiteSpace( map.MapName ) ||
					(go.Flags & GameObjectFlags.Loading) != 0 || (child.Flags & GameObjectFlags.NotSaved) == 0 ) return false;
				found = true;
			}
			child = go;
		}
		if ( !found && !SceneLeaf( root ) ) return false;
		foreach ( var part in root.GetComponentsInChildren<Component>( true, false ) )
			if ( part is Ownable || part is Player || part.GameObject.IsProxy ||
				(part.GameObject.Network.Owner is not null && !part.GameObject.Network.Owner.IsHost) ) return false;
		return true;
	}

	static bool Available( GameObject root )
	{
		if ( !Supported( root ) ) return false;
		if ( root.GetComponent<Ownable>( true ).IsValid() ) return root.GetComponent<Ownable>()?.Owner is not null;
		var peer = Partner( root );
		// Replicated map doors are proxies on guests. Only the host has authoritative
		// loader flags and may grant installation through LocalMap and Allowed.
		if ( !Networking.IsHost ) return PreviewLeaf( root ) && (peer is null || PreviewLeaf( peer ));
		return MapLeaf( root ) && (peer is null || MapLeaf( peer )) && Partner( root ) == peer;
	}

	static bool PreviewLeaf( GameObject root )
	{
		for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
		{
			if ( go.GetComponent<Ownable>( true ).IsValid() ) return false;
			var map = go.GetComponent<MapInstance>( true );
			if ( map.IsValid() ) return map.Active && map.IsLoaded;
		}
		return SceneLeaf( root );
	}

	// A Workshop map can be the active SceneFile itself. Verify the saved object
	// chain and the exact native component, never a model name or a runtime child.
	// Hold only IDs so a cached match cannot keep an unloaded scene alive.
	static readonly Dictionary<Guid, List<Guid>> authored = new();

	static bool SceneLeaf( GameObject leaf )
	{
		var scene = leaf.Scene;
		var door = leaf.GetComponent<Sandbox.Mapping.Door>();
		if ( !door.IsValid() || scene.Source is not SceneFile source || source.Id == Guid.Empty ||
			source.GameObjects is null ) return false;

		if ( authored.TryGetValue( door.Id, out var path ) && path[0] == source.Id && path[1] == scene.Id )
		{
			var node = leaf;
			for ( var i = 2; i < path.Count; i++ )
			{
				if ( !node.IsValid() || node == scene || node.Id != path[i] ) return false;
				node = node.Parent;
			}
			return node == scene;
		}

		try
		{
			var saved = SavedObject( leaf, source, 0 );
			if ( saved is null || saved["Components"] is not System.Text.Json.Nodes.JsonArray components ) return false;
			var id = door.Id.ToString( "D" );
			foreach ( var part in components )
			{
				if ( part?["__type"]?.ToString() != "Sandbox.Mapping.Door" || part["__guid"]?.ToString() != id ) continue;
				var ids = new List<Guid> { source.Id, scene.Id };
				for ( var go = leaf; go.IsValid() && go != scene; go = go.Parent ) ids.Add( go.Id );
				if ( authored.Count >= 512 ) authored.Clear();
				authored[door.Id] = ids;
				return true;
			}
		}
		catch { return false; }
		return false;
	}

	static System.Text.Json.Nodes.JsonObject SavedObject( GameObject node, SceneFile source, int depth )
	{
		if ( !node.IsValid() || depth >= 64 ) return null;
		var id = node.Id.ToString( "D" );
		if ( node.Parent == node.Scene )
		{
			foreach ( var root in source.GameObjects )
				if ( root?["__guid"]?.ToString() == id ) return root;
			return null;
		}
		var parent = SavedObject( node.Parent, source, depth + 1 );
		if ( parent is null || parent["Children"] is not System.Text.Json.Nodes.JsonArray children ) return null;
		foreach ( var child in children )
			if ( child is System.Text.Json.Nodes.JsonObject row && row["__guid"]?.ToString() == id ) return row;
		return null;
	}

	public static bool CanFit( GameObject root )
	{
		return Supported( root ) && Stationary( root );
	}

	static bool Stationary( GameObject root )
	{
		var door = root.GetComponent<Sandbox.Mapping.Door>();
		var other = door.LinkedDoor;
		return (other is null || (!other.IsLocked && other.State == door.State)) &&
			!door.IsLocked && (door.State is Sandbox.Mapping.Door.DoorState.Open or Sandbox.Mapping.Door.DoorState.Closed);
	}

	public static void RetireClaim( CircuitDoorDevice device )
	{
		if ( !Networking.IsHost || !device.IsValid() || device.MapInstaller == Guid.Empty ||
			Connection.Find( device.MapInstaller ) is not null ) return;
		var root = device.GameObject;
		if ( !root.IsValid() || root.IsDestroyed || root.GetComponent<CircuitDoorDevice>( true ) != device ) return;
		if ( device.MapLockHeld && Available( root ) && !root.GetComponent<Ownable>( true ).IsValid() &&
			Fitting( root ) == device && CheckLinks( root ) && device.HoldsMapLock() )
		{
			var door = root.GetComponent<Sandbox.Mapping.Door>();
			door.IsLocked = false;
			if ( door.LinkedDoor.IsValid() ) door.LinkedDoor.IsLocked = false;
		}
		device.Enabled = false;
		device.Destroy();
		if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
	}

	public static bool Open( GameObject root )
	{
		if ( !Has( root ) ) return false;
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		return door.State != Sandbox.Mapping.Door.DoorState.Closed ||
			(Partner( root ) is not null && door.LinkedDoor.State != Sandbox.Mapping.Door.DoorState.Closed);
	}

	public static bool Locked( GameObject root )
	{
		if ( !Has( root ) ) return true;
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		return door.IsLocked || (Partner( root ) is not null && door.LinkedDoor.IsLocked);
	}

	static bool Allowed( GameObject root, Connection caller, string action )
	{
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || Connection.Find( caller.Id ) != caller ||
			!root.IsValid() ) return false;
		var peer = Partner( root );
		var owned = root.GetComponent<Ownable>( true ).IsValid();
		if ( owned ? !Supported( root ) : !LocalMap( root, caller ) ) return false;
		return PermitLeaf( root, caller, action, owned ) && (peer is null || PermitLeaf( peer, caller, action, owned )) &&
			Partner( root ) == peer && CheckLinks( root );
	}

	static bool PermitLeaf( GameObject root, Connection caller, string action, bool owned )
	{
		if ( !root.IsValid() || !OwnableExtensions.HasAccess( root, caller ) ) return false;
		var direct = root.GetComponent<Ownable>( true );
		if ( direct.IsValid() != owned || (owned && (!direct.Active || direct.Owner != caller)) ) return false;
		if ( !owned )
		{
			var device = Fitting( root );
			if ( action == "install" && !device.IsValid() ) return Stationary( root );
			if ( (action == "install" || action == "lock" || action == "unlock") &&
				(!device.IsValid() || device.MapInstaller != caller.Id) ) return false;
		}
		else
		{
			for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
			{
				if ( go.IsProxy || (go.Network.Owner is not null && go.Network.Owner != caller) ) return false;
				foreach ( var owner in go.Components.GetAll<Ownable>( FindMode.EverythingInSelf ) )
					if ( owner.Owner != caller ) return false;
			}
		}
		var door = root.GetComponent<Sandbox.Mapping.Door>();
		if ( door.LinkedDoor.IsValid() && door.LinkedDoor.IsLocked != door.IsLocked ) return false;
		// An explicit unlock can cancel a pending close lock even if the leaves finish at different times.
		if ( action == "unlock" && !door.IsLocked ) return Fitting( root )?.RelockPending == true;
		// An authorized request can queue while either leaf is moving. Only the host
		// adapter can queue it. Native lock mutation still requires both leaves shut.
		if ( action == "lock" && !door.IsLocked && Open( root ) )
			return Fitting( root )?.Active == true;
		if ( door.LinkedDoor.IsValid() && door.LinkedDoor.State != door.State ) return false;
		if ( door.State is Sandbox.Mapping.Door.DoorState.Opening or Sandbox.Mapping.Door.DoorState.Closing ) return false;
		if ( action == "unlock" ) return door.IsLocked;
		if ( door.IsLocked ) return false;
		if ( action == "install" ) return Stationary( root );
		if ( door.State == Sandbox.Mapping.Door.DoorState.Closed &&
			(action == "open" || action == "use" || action == "push" || action == "pull") )
		{
			var fitting = Fitting( root );
			if ( fitting.IsValid() && fitting.RelockPending && fitting.UnlockUntil != 0 &&
				!(Time.NowDouble < fitting.UnlockUntil) ) return false;
		}
		if ( action == "use" ) return true;
		if ( action == "close" ) return Open( root );
		return !Open( root ) && (action == "lock" || action == "open" ||
			action == "push" || action == "pull");
	}

	static bool Act( GameObject root, Connection caller, string action )
	{
		if ( action == "install" || !Allowed( root, caller, action ) ) return false;
		var door = root.GetComponent<Sandbox.Mapping.Door>();
		if ( action == "lock" || action == "unlock" )
		{
			var other = door.LinkedDoor;
			var device = Fitting( root );
			var locked = action == "lock";
			if ( locked && Open( root ) ) return false;
			var previous = door.IsLocked;
			try
			{
				door.IsLocked = locked;
				if ( other.IsValid() ) other.IsLocked = locked;
				if ( door.IsLocked != locked || (other is not null && (!other.IsValid() || other.IsLocked != locked)) ) return false;
			}
			finally
			{
				if ( !door.IsValid() || door.IsLocked != locked || (other is not null && (!other.IsValid() || other.IsLocked != locked)) )
				{
					if ( door.IsValid() ) door.IsLocked = previous;
					if ( other.IsValid() ) other.IsLocked = previous;
				}
			}
			if ( device.IsValid() )
			{
				var fittedLeaf = device.GameObject == root ? door : other;
				device.RecordLock( locked ? caller : null, null, locked ? fittedLeaf : null );
				device.UnlockUntil = 0;
				device.ManualLockPending = false;
				device.RelockPending = false;
			}
			return true;
		}
		// Leave pivot, slide, sounds, callbacks and automatic closing to Sandbox.
		var peer = Partner( root );
		var close = action == "close" || (action == "use" && Open( root ));
		if ( close ) door.Close();
		else
		{
			var player = Player.FindForConnection( caller );
			door.Open( player.IsValid() ? player.GameObject : null );
		}
		if ( !door.IsValid() || Partner( root ) != peer ) return false;
		if ( !MovingTo( door, close ) || (peer is not null && !MovingTo( door.LinkedDoor, close )) ) return false;
		var fitting = Fitting( root );
		if ( fitting.IsValid() ) fitting.UnlockUntil = 0;
		return true;
	}

	static bool MovingTo( Sandbox.Mapping.Door door, bool close )
	{
		return close ? door.State is Sandbox.Mapping.Door.DoorState.Closed or Sandbox.Mapping.Door.DoorState.Closing
			: door.State is Sandbox.Mapping.Door.DoorState.Open or Sandbox.Mapping.Door.DoorState.Opening;
	}

	static bool Detach( GameObject root )
		=> Networking.IsHost && Available( root ) && CheckLinks( root ) && CanFit( root );
}
