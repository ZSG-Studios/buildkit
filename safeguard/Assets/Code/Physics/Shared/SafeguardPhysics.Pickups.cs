namespace Buildkit.Safeguard;

// World pickups: non-solid to players, harmless, merged, capped per area and despawned. See ISafeguardPickup.
public sealed partial class SafeguardPhysics
{
	/// <summary>Networked tag on a registered pickup's root and colliders: players only trigger it, pickups ignore each other.</summary>
	public static string PickupTag => Tags.Pickup;

	private sealed class PickupEntry
	{
		public ISafeguardPickup Pickup;
		public GameObject Root;
		public RealTimeSince Age;
		public long Order;
	}

	private readonly List<PickupEntry> pickups = new();
	private RealTimeSince sincePickupTick = 10;

	/// <summary>
	/// Host: put a pickup under prop safety. Call once after it is spawned (networked). <paramref name="pickup"/> must be a
	/// component on the pickup's root object. Safe to call again; returns false when it cannot be registered.
	/// </summary>
	public static bool RegisterPickup( ISafeguardPickup pickup )
	{
		if ( !Networking.IsHost || pickup is not Component component || !component.IsValid() ) return false;
		if ( Current is not { } system || component.Scene != system.Scene ) return false;
		var root = component.GameObject.Root;
		if ( system.pickups.Any( x => x.Root == root ) ) return true;

		// A pickup is never a tracked prop: no prop ghosting, no unfrozen caps.
		if ( root.Components.Get<SafeguardProp>() is { } previous )
		{
			if ( previous.Ghosted ) SetGhost( previous, false, null );
			previous.Destroy();
		}
		system.pickups.Add( new PickupEntry { Pickup = pickup, Root = root, Age = 0, Order = ++system.order } );
		if ( rules.PickupsOn ) SetPickupTag( root, true );
		return true;
	}

	/// <summary>True when <paramref name="go"/>'s root is a registered, protected pickup (any machine).</summary>
	public static bool IsPickup( GameObject go ) => go.IsValid() && go.Root.Tags.Has( PickupTag );

	private static void SetPickupTag( GameObject root, bool on )
	{
		SetTag( root, PickupTag, on );
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( collider.GameObject != root ) SetTag( collider.GameObject, PickupTag, on );
		}
	}

	private void PickupTick( SafeguardPhysicsRules current )
	{
		pickups.RemoveAll( x => x.Pickup is not Component c || !c.IsValid() || !x.Root.IsValid() || x.Root.IsDestroyed );
		if ( pickups.Count == 0 ) return;

		var on = current.PickupsOn;
		foreach ( var entry in pickups )
		{
			if ( entry.Root.Tags.Has( PickupTag ) != on ) SetPickupTag( entry.Root, on );
		}
		if ( !on ) return;

		foreach ( var entry in pickups ) LimitPickupSpeed( entry.Root, current.PickupMaxSpeed );

		if ( sincePickupTick < 0.25f ) return;
		sincePickupTick = 0;

		// Oldest first: an older pickup absorbs newer ones and survives caps longest.
		pickups.Sort( ( a, b ) => a.Order.CompareTo( b.Order ) );

		if ( current.PickupLifetime > 0 )
		{
			foreach ( var entry in pickups.Where( x => x.Age > current.PickupLifetime ).ToList() )
				Expire( entry, $"older than {current.PickupLifetime} s" );
		}

		if ( current.PickupMergeRadius > 0 ) MergeNear( current.PickupMergeRadius );

		if ( current.PickupsPerArea > 0 && current.PickupAreaRadius > 0 )
		{
			foreach ( var entry in pickups.ToList() )
			{
				if ( !Alive( entry ) ) continue;
				var area = pickups.Where( x => Alive( x ) && Near( x, entry, current.PickupAreaRadius ) ).ToList();
				var extra = area.Count - current.PickupsPerArea;
				// Over the area cap: fold the newest into an older one of the same kind, else remove the oldest.
				for ( var i = area.Count - 1; i >= 0 && extra > 0; i-- )
				{
					var newest = area[i];
					var into = area.Take( i ).FirstOrDefault( x => Alive( x ) && x.Pickup.PickupKind == newest.Pickup.PickupKind );
					if ( into is not null && Absorb( into, newest ) ) extra--;
				}
				foreach ( var oldest in area.Where( Alive ).Take( Math.Max( 0, extra ) ).ToList() )
					Expire( oldest, $"more than {current.PickupsPerArea} pickups within {current.PickupAreaRadius} units" );
			}
		}

		if ( current.MaxPickupsTotal > 0 )
		{
			var alive = pickups.Where( Alive ).ToList();
			foreach ( var entry in alive.Take( Math.Max( 0, alive.Count - current.MaxPickupsTotal ) ).ToList() )
				Expire( entry, $"more than {current.MaxPickupsTotal} pickups on the server" );
		}

		pickups.RemoveAll( x => !Alive( x ) );
	}

	private void MergeNear( int radius )
	{
		for ( var i = 0; i < pickups.Count; i++ )
		{
			var keep = pickups[i];
			if ( !Alive( keep ) ) continue;
			for ( var j = i + 1; j < pickups.Count; j++ )
			{
				var other = pickups[j];
				if ( !Alive( other ) || other.Pickup.PickupKind != keep.Pickup.PickupKind || !Near( keep, other, radius ) ) continue;
				// Merge once both have landed: a pickup still flying past is left alone.
				if ( Speed( other.Root ) > 30f ) continue;
				Absorb( keep, other );
			}
		}
	}

	private static bool Absorb( PickupEntry into, PickupEntry other )
	{
		bool merged;
		try { merged = into.Pickup.TryAbsorb( other.Pickup ); }
		catch ( Exception e ) { Log.Warning( $"[safeguard.physics] pickup merge failed: {e.Message}" ); merged = false; }
		if ( !merged ) return false;
		other.Root.Destroy();
		return true;
	}

	private static void Expire( PickupEntry entry, string reason )
	{
		if ( !Alive( entry ) ) return;
		try { entry.Pickup.OnPickupExpired( reason ); }
		catch ( Exception e ) { Log.Warning( $"[safeguard.physics] pickup expiry hook failed: {e.Message}" ); }
		Log.Info( $"[safeguard.physics] removed pickup {entry.Root.Name} ({entry.Pickup.PickupKind}): {reason}" );
		entry.Root.Destroy();
	}

	private static bool Alive( PickupEntry entry ) => entry.Root.IsValid() && !entry.Root.IsDestroyed;

	private static bool Near( PickupEntry a, PickupEntry b, int radius ) =>
		a.Root.WorldPosition.DistanceSquared( b.Root.WorldPosition ) <= (float)radius * radius;

	private static void LimitPickupSpeed( GameObject root, int maxSpeed )
	{
		if ( maxSpeed <= 0 ) return;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( !body.MotionEnabled ) continue;
			var speed = body.Velocity.Length;
			if ( speed > maxSpeed ) body.Velocity = body.Velocity * (maxSpeed / speed);
			if ( body.AngularVelocity.Length > 20f ) body.AngularVelocity = body.AngularVelocity.Normal * 20f;
		}
	}
}
