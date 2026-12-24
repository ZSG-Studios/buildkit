AccessHooks.State().Host = new AccessStepAdapter();

/// <summary>One stateless object that answers for the host side.</summary>
public sealed class AccessStepAdapter : AccessStepApi
{
	static readonly AccessServer server = new();
	public override float Step( BaseSandboxWeapon weapon, Connection caller, bool held ) => server.Step( weapon, caller, held );
}

/// <summary>A fitted-lock provider. Override all five and pass it to AccessDoorBridge.Install. It is an object
/// so a script reload moves it to the rebuilt code.</summary>
public class AccessDoorApi
{
	public virtual Component Resolve( GameObject hit ) => null;
	public virtual bool Locked( GameObject root, bool electronic ) => false;
	public virtual bool Allowed( GameObject root, GameObject actor, bool electronic ) => false;
	public virtual bool Unlock( GameObject root, GameObject actor, bool electronic ) => false;
	public virtual string Stamp( GameObject root ) => null;
	/// <summary>True when this provider decides itself whether another player's lock may be picked or hacked.
	/// Without it only the door's owner gets as far as Allowed.</summary>
	public virtual bool AllowsOthers( GameObject root ) => false;
}

/// <summary>Holds callbacks installed as delegates. A script reload can drop or keep running them.</summary>
public sealed class AccessDoorDelegates : AccessDoorApi
{
	public System.Func<GameObject, Component> OnResolve;
	public System.Func<GameObject, bool, bool> OnLocked;
	public System.Func<GameObject, GameObject, bool, bool> OnAllowed;
	public System.Func<GameObject, GameObject, bool, bool> OnUnlock;
	public System.Func<GameObject, string> OnStamp;
	public override Component Resolve( GameObject hit ) => OnResolve?.Invoke( hit );
	public override bool Locked( GameObject root, bool electronic ) => OnLocked?.Invoke( root, electronic ) == true;
	public override bool Allowed( GameObject root, GameObject actor, bool electronic ) => OnAllowed?.Invoke( root, actor, electronic ) == true;
	public override bool Unlock( GameObject root, GameObject actor, bool electronic ) => OnUnlock?.Invoke( root, actor, electronic ) == true;
	public override string Stamp( GameObject root ) => OnStamp?.Invoke( root );
}

/// <summary>Optional server installation. Only engine types cross the addon boundary.</summary>
public sealed class AccessDoorBridge
{
	static readonly AccessDoorBridge state = new();
	public static AccessDoorBridge State() => state;
	public int Revision { get; private set; }
	/// <summary>The installed provider, or null.</summary>
	public AccessDoorApi Host { get; private set; }
	public Component Resolve( GameObject hit ) => Host is null ? null : Host.Resolve( hit );
	public bool Locked( GameObject root, bool electronic ) => Host is not null && Host.Locked( root, electronic );
	public bool Allowed( GameObject root, GameObject actor, bool electronic ) => Host is not null && Host.Allowed( root, actor, electronic );
	public bool Unlock( GameObject root, GameObject actor, bool electronic ) => Host is not null && Host.Unlock( root, actor, electronic );
	public string Stamp( GameObject root ) => Host is null ? null : Host.Stamp( root );
	public bool AllowsOthers( GameObject root ) => Host is not null && Host.AllowsOthers( root );

	/// <summary>Reload-safe installation. Null removes the provider.</summary>
	public static void Install( AccessDoorApi host )
	{
		state.Revision++;
		state.Host = host;
	}

	public static void Install( System.Func<GameObject, Component> resolve,
		System.Func<GameObject, bool, bool> locked,
		System.Func<GameObject, GameObject, bool, bool> allowed,
		System.Func<GameObject, GameObject, bool, bool> unlock,
		System.Func<GameObject, string> stamp ) =>
		Install( new AccessDoorDelegates { OnResolve = resolve, OnLocked = locked, OnAllowed = allowed, OnUnlock = unlock, OnStamp = stamp } );
}

/// <summary>Per-caller one-second sliding window. Keep only recent timestamps, never engine objects.</summary>
public sealed class AccessRate
{
	readonly Dictionary<Guid, List<double>> times = new();
	readonly List<Guid> empty = new();
	double lastSweep = double.NegativeInfinity;

	static void Trim( List<double> row, double now )
	{
		// A clock rollback can leave future samples behind a still-valid first sample.
		while ( row.Count > 0 && row[row.Count - 1] > now ) row.RemoveAt( row.Count - 1 );
		while ( row.Count > 0 && row[0] <= now - 1.0 ) row.RemoveAt( 0 );
	}

	public bool TryUse( Guid id, double now, int limit )
	{
		if ( !double.IsFinite( now ) ) return false;
		if ( now < lastSweep || now >= lastSweep + 1.0 )
		{
			lastSweep = now;
			empty.Clear();
			foreach ( var pair in times )
			{
				Trim( pair.Value, now );
				if ( pair.Value.Count == 0 ) empty.Add( pair.Key );
			}
			foreach ( var key in empty ) times.Remove( key );
		}
		if ( !times.TryGetValue( id, out var row ) )
		{
			row = new List<double>();
			times[id] = row;
		}
		Trim( row, now );
		if ( row.Count >= limit ) return false;
		row.Add( now );
		return true;
	}
}

/// <summary>One uninterrupted hold. Only the server supplies timestamps.</summary>
public sealed class AccessHold
{
	public const double MaxGap = 0.4;
	public const double PickSeconds = 3.0;
	public const double HackSeconds = 5.0;

	bool started, electronic, ended;
	int itemsRevision;
	double first, last;

	public void Cancel() => ended = true;

	public bool Expired( double now ) => ended || !double.IsFinite( now ) ||
		(started && (now < last || now > last + MaxGap || itemsRevision != AccessGameItems.Revision()));

	public float Advance( double now, bool hack )
	{
		if ( Expired( now ) || (started && electronic != hack) || !AccessGameItems.Allows( hack ? "hackpad" : "lockpick" ) )
		{
			Cancel();
			return -1f;
		}
		if ( !started )
		{
			started = true;
			itemsRevision = AccessGameItems.Revision();
			first = now;
			electronic = hack;
		}
		last = now;
		var duration = electronic ? HackSeconds : PickSeconds;
		if ( now < first + duration ) return Math.Clamp( (float)((now - first) / duration), 0.0001f, 0.9999f );
		ended = true;
		return 1f;
	}
}

/// <summary>Identity only. An interrupted hold never retains a scene, pawn or door.</summary>
public sealed class AccessAttempt
{
	public readonly AccessHold Hold = new();
	public Guid PlayerId { get; set; }
	public Guid WeaponId { get; set; }
	public Guid RootId { get; set; }
	public Guid DeviceId { get; set; }
	public Guid LeafId { get; set; }
	public int Revision { get; set; }
	public Guid AttributionId { get; set; }
	public Guid OwnerId { get; set; }
	public Guid NetworkOwnerId { get; set; }
	public bool Mapped { get; set; }
	public bool Claimed { get; set; }
	public string Stamp { get; set; }
}

/// <summary>Only a held/released bit crosses the weapon boundary. Resolve the actual first hit on every step.</summary>
public sealed class AccessServer
{
	public const float Reach = 96f;
	readonly Dictionary<Guid, AccessAttempt> active = new();
	readonly List<Guid> stale = new();
	readonly AccessRate updates = new();
	readonly AccessRate starts = new();
	bool busy;

	static bool Finite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	public static bool InReach( Vector3 eye, Vector3 point ) =>
		Finite( eye ) && Finite( point ) && eye.Distance( point ) <= Reach;

	public float Step( BaseSandboxWeapon weapon, Connection caller, bool held )
	{
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || busy ) return -1f;
		var id = caller.Id;
		active.TryGetValue( id, out var prior );
		// A delayed holster or disable can arrive after another weapon has started a hold.
		// Match by component identity even when the releasing weapon is no longer equipped.
		if ( !held && (prior is null || !weapon.IsValid() || weapon.Id != prior.WeaponId) ) return 0f;

		// Consume before callbacks so a refusal or exception cannot retain authorization.
		active.Remove( id );
		if ( !held )
		{
			prior?.Hold.Cancel();
			return 0f;
		}

		busy = true;
		try
		{
			var now = Time.NowDouble;
			if ( !double.IsFinite( now ) || Connection.Find( id ) != caller || !updates.TryUse( id, now, 24 ) ||
				// A guest's first request arrives before the command that carries the button, which is sent after
				// Update. The hold still cannot finish without the host seeing it.
				((prior is not null || caller == Connection.Local) && !caller.Down( "attack1" )) ||
				caller.Down( "reload" ) ) return -1f;
			if ( prior is null )
			{
				stale.Clear();
				foreach ( var pair in active )
					if ( pair.Value.Hold.Expired( now ) || Connection.Find( pair.Key ) is null ) stale.Add( pair.Key );
				foreach ( var key in stale ) active.Remove( key );
				if ( !starts.TryUse( id, now, 10 ) )
					return -1f;
			}
			return Advance( weapon, caller, now, prior );
		}
		catch
		{
			// External game hooks can throw even during the initial claim query.
			// Never retry an action or leave progress available to a later heartbeat.
			active.Remove( id );
			prior?.Hold.Cancel();
			return -1f;
		}
		finally
		{
			busy = false;
		}
	}

	// Check the carried item itself. A holstered or remotely controlled weapon cannot act.
	static bool Equipped( BaseSandboxWeapon weapon, Player player, PlayerInventory inventory, Connection caller )
	{
		if ( !weapon.IsValid() || !weapon.Active || weapon.GameObject.IsDestroyed || weapon.Scene != Game.ActiveScene ||
			!player.IsValid() || !player.Active || player.GameObject.IsDestroyed || player.Network.Owner != caller ||
			!(player.Health > 0) || !inventory.IsValid() || !inventory.Active || inventory.Player != player ) return false;
		return weapon.GetComponentInParent<Player>( true ) == player && weapon.Inventory == inventory &&
			inventory.ActiveWeapon == weapon && inventory.Weapons.Contains( weapon );
	}

	// A fitted lock owns the action only on its own leaf. Never reinterpret a
	// rejected native hierarchy as an ordinary fitted prop.
	public static bool MatchesLeaf( GameObject hit, GameObject root, Guid leafId )
	{
		if ( !hit.IsValid() || !root.IsValid() ) return false;
		var native = hit.GetComponentInParent<Sandbox.Mapping.Door>( true );
		if ( !native.IsValid() ) return leafId == Guid.Empty && !root.GetComponent<Sandbox.Mapping.Door>( true ).IsValid();
		return native.Id == leafId && native.GameObject == root &&
			AccessMappedDoor.Resolve( hit, true ) == root && AccessMappedDoor.Locked( root, true );
	}

	static bool FittedMapAllowed( GameObject root, Connection caller, bool claimed )
	{
		for ( var go = root; go.IsValid() && go != root.Scene; go = go.Parent )
		{
			var owned = go.GetComponent<Ownable>( true );
			if ( go.IsProxy || (owned.IsValid() && owned.Owner != caller) ||
				(go.Network.Owner is not null && go.Network.Owner != caller) ) return false;
		}
		var door = root.GetComponent<Sandbox.Mapping.Door>();
		foreach ( var other in root.Scene.GetAllComponents<Sandbox.Mapping.Door>() )
			if ( other.IsValid() && other != door.LinkedDoor && other != door &&
				(other.LinkedDoor == door || (door.LinkedDoor is not null && other.LinkedDoor == door.LinkedDoor)) ) return false;
		if ( !claimed ) return caller.IsHost && caller == Connection.Local;
		var policy = AccessMapPolicy.State();
		return policy.CanAct && policy.Permits( root, caller, "unlock" );
	}

	float Advance( BaseSandboxWeapon weapon, Connection caller, double now, AccessAttempt prior )
	{
		var electronic = weapon is AccessHackpadWeapon;
		if ( !weapon.IsValid() || (!electronic && weapon is not AccessLockpickWeapon) ) return -1f;
		var item = electronic ? "hackpad" : "lockpick";
		var itemsRevision = AccessGameItems.Revision();
		if ( !AccessGameItems.Allows( item ) || (prior is not null && prior.Hold.Expired( now )) ) return -1f;
		var player = weapon.GetComponentInParent<Player>( true );
		if ( !player.IsValid() ) return -1f;
		var inventory = player.GetComponent<PlayerInventory>();
		if ( !Equipped( weapon, player, inventory, caller ) ) return -1f;
		var actor = player.GameObject;

		var ray = player.EyeTransform.ForwardRay;
		var end = ray.Project( Reach );
		if ( !Finite( ray.Position ) || !Finite( end ) ) return -1f;
		var hit = player.Scene.Trace.Ray( ray.Position, end ).IgnoreGameObjectHierarchy( actor ).Run();
		if ( !hit.Hit || hit.StartedSolid || !hit.GameObject.IsValid() || hit.GameObject.IsDestroyed ||
			!InReach( ray.Position, hit.HitPosition ) ) return -1f;

		var bridge = AccessDoorBridge.State();
		var revision = bridge.Revision;
		var fitted = bridge.Resolve( hit.GameObject );
		if ( fitted is not null && (!fitted.IsValid() || !fitted.Active) ) return -1f;
		var leaf = AccessMappedDoor.Resolve( hit.GameObject, fitted.IsValid() );
		var mapped = !fitted.IsValid();
		if ( mapped && !leaf.IsValid() ) return -1f;
		var root = mapped ? leaf : fitted.GameObject;
		var leafId = leaf.IsValid() ? leaf.GetComponent<Sandbox.Mapping.Door>().Id : Guid.Empty;
		if ( !mapped && !MatchesLeaf( hit.GameObject, root, leafId ) ) return -1f;
		if ( root.IsDestroyed || root.IsProxy || root.Scene != player.Scene || (mapped && electronic) ||
			!OwnableExtensions.HasAccess( hit.GameObject, caller ) || !OwnableExtensions.HasAccess( root, caller ) ) return -1f;
		var attribution = root.GetComponentInParent<Ownable>( true );
		var others = attribution.IsValid() && attribution.Owner != caller;
		if ( others && (mapped || !bridge.AllowsOthers( root )) ) return -1f;
		var owner = attribution.IsValid() ? attribution.Owner?.Id ?? Guid.Empty : Guid.Empty;
		var ownership = attribution.IsValid() ? attribution.Id : Guid.Empty;
		var networkOwner = root.Network.Owner?.Id ?? Guid.Empty;
		var claimed = leaf.IsValid() && AccessMapPolicy.Claimed( root );
		var kind = "";
		Component device;
		if ( mapped )
		{
			device = root.GetComponent<Sandbox.Mapping.Door>( true );
			if ( !AccessMappedDoor.Locked( root ) ||
				(prior is null && !AccessMappedDoor.Allowed( root, actor )) ) return -1f;
		}
		else
		{
			device = fitted;
			if ( prior is null && leaf.IsValid() && !FittedMapAllowed( root, caller, claimed ) ) return -1f;
			if ( !bridge.Locked( root, electronic ) ||
				!bridge.Allowed( root, actor, electronic ) ) return -1f;
			kind = bridge.Stamp( root );
			if ( string.IsNullOrEmpty( kind ) ) return -1f;
		}
		if ( AccessGameItems.Revision() != itemsRevision || bridge.Revision != revision || !device.IsValid() || !device.Active || device.GameObject != root ||
			root.IsDestroyed ) return -1f;
		var attempt = prior ?? new AccessAttempt
		{
			PlayerId = player.Id, WeaponId = weapon.Id, RootId = root.Id, DeviceId = device.Id,
			Revision = revision, AttributionId = ownership, OwnerId = owner, NetworkOwnerId = networkOwner,
			Mapped = mapped, LeafId = leafId, Claimed = claimed, Stamp = kind
		};
		if ( attempt.PlayerId != player.Id || attempt.WeaponId != weapon.Id || attempt.RootId != root.Id ||
			attempt.DeviceId != device.Id || attempt.Revision != revision || attempt.AttributionId != ownership ||
			attempt.OwnerId != owner || attempt.NetworkOwnerId != networkOwner || attempt.Mapped != mapped ||
			attempt.LeafId != leafId || attempt.Claimed != claimed || attempt.Stamp != kind ) return -1f;

		var progress = attempt.Hold.Advance( now, electronic );
		if ( progress < 1f )
		{
			if ( progress > 0f ) active[caller.Id] = attempt;
			return progress;
		}
		if ( !mapped && leaf.IsValid() && (!FittedMapAllowed( root, caller, claimed ) ||
			AccessMapPolicy.Claimed( root ) != claimed) ) return -1f;
		// Permission hooks may have changed the live component on the same object.
		// Match the exact lookup used by the relevant adapter before handing off.
		if ( !Equipped( weapon, player, inventory, caller ) || actor.GetComponent<Player>() != player ||
			!root.IsValid() || root.IsDestroyed || root.IsProxy || !device.IsValid() || !device.Active ||
			root.GetComponentInParent<Ownable>( true ) != attribution ||
			(attribution.IsValid() && (attribution.Owner?.Id ?? Guid.Empty) != owner) ||
			(root.Network.Owner?.Id ?? Guid.Empty) != networkOwner || bridge.Revision != revision ) return -1f;
		if ( mapped )
		{
			if ( device is not Sandbox.Mapping.Door || root.GetComponent<Sandbox.Mapping.Door>() != device ||
				AccessMappedDoor.Resolve( hit.GameObject ) != root || AccessMapPolicy.Claimed( root ) != attempt.Claimed ||
				bridge.Resolve( hit.GameObject ) is not null ) return -1f;
		}
		else if ( bridge.Resolve( hit.GameObject ) != device ||
			bridge.Stamp( root ) != attempt.Stamp ||
			!MatchesLeaf( hit.GameObject, root, attempt.LeafId ) ) return -1f;

		if ( bridge.Revision != revision || AccessGameItems.Revision() != itemsRevision || !AccessGameItems.Allows( item ) ) return -1f;
		var unlocked = mapped ? AccessMappedDoor.Unlock( root, actor ) : bridge.Unlock( root, actor, electronic );
		if ( unlocked && others && attribution.IsValid() && attribution.Owner is { } victim )
			Notices.SendNotice( victim, "lock_open", Color.Orange, electronic ?
				"Someone hacked your lock" : "Someone picked your lock", 5 );
		return unlocked ? 1f : -1f;
	}
}
