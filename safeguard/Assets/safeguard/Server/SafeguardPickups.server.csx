public sealed class SafeguardPickups
{
	readonly List<SafeguardPickupEntry> pickups = new();
	RealTimeSince sincePickupTick = 10;
	bool ticking;
	public bool Contains( GameObject root ) => pickups.Any( entry => entry.Root == root );

	public bool Register( GameObject root, string kind, SafeguardPickupHooks hooks )
	{
		if ( ticking || string.IsNullOrWhiteSpace( kind ) ) return false;
		if ( Contains( root ) ) return true;
		pickups.Add( new SafeguardPickupEntry { Root = root, Kind = kind, Hooks = hooks, Age = 0 } );
		SetPickupTag( root, true );
		return true;
	}

	public void Tick( SafeguardPhysicsRules current )
	{
		if ( ticking ) return;
		ticking = true;
		try { PickupTick( current ); }
		finally { ticking = false; }
	}

	private static void SetPickupTag( GameObject root, bool on )
	{
		SafeguardPhysics.SetTag( root, SafeguardPhysics.PickupTag(), on );
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( collider.GameObject != root ) SafeguardPhysics.SetTag( collider.GameObject, SafeguardPhysics.PickupTag(), on );
		}
	}

	private void PickupTick( SafeguardPhysicsRules current )
	{
		pickups.RemoveAll( x => !x.Root.IsValid() || x.Root.IsDestroyed );
		if ( pickups.Count == 0 ) return;

		var on = current.PickupsOn;
		foreach ( var entry in pickups )
		{
			if ( entry.Root.Tags.Has( SafeguardPhysics.PickupTag() ) != on ) SetPickupTag( entry.Root, on );
		}
		if ( !on ) return;

		foreach ( var entry in pickups ) LimitPickupSpeed( entry.Root, current.PickupMaxSpeed );

		if ( sincePickupTick < 0.25f ) return;
		sincePickupTick = 0;

		// Oldest first: an older pickup absorbs newer ones and survives caps longest.

		if ( current.PickupLifetime > 0 )
		{
			foreach ( var entry in pickups.Where( x => x.Age > current.PickupLifetime && Due( x ) ).ToList() )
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
					var into = area.Take( i ).FirstOrDefault( x => Alive( x ) && x.Kind == newest.Kind );
					if ( into is not null && Absorb( into, newest ) ) extra--;
				}
				foreach ( var oldest in area.Where( x => Alive( x ) && Due( x ) ).Take( Math.Max( 0, extra ) ).ToList() )
					Expire( oldest, $"more than {current.PickupsPerArea} pickups within {current.PickupAreaRadius} units" );
			}
		}

		if ( current.MaxPickupsTotal > 0 )
		{
			var alive = pickups.Where( x => Alive( x ) ).ToList();
			foreach ( var entry in alive.Where( x => Due( x ) ).Take( Math.Max( 0, alive.Count - current.MaxPickupsTotal ) ).ToList() )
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
				if ( !Alive( other ) || other.Kind != keep.Kind || !Near( keep, other, radius ) ) continue;
				// Merge once both have landed: a pickup still flying past is left alone.
				if ( SafeguardPhysics.Speed( other.Root ) > 30f ) continue;
				Absorb( keep, other );
			}
		}
	}

	private static bool Absorb( SafeguardPickupEntry into, SafeguardPickupEntry other )
	{
		bool merged;
		try { merged = into.Hooks is not null && into.Hooks.Absorb( other.Root ); }
		catch ( Exception e ) { Log.Warning( $"[safeguard.physics] pickup merge failed: {e.Message}" ); merged = false; }
		if ( !merged || !Alive( into ) || !Alive( other ) ) return false;
		other.Root.Destroy();
		return true;
	}

	/// <summary>A pickup is removed only after its record ran. A failed record keeps it and is tried again.</summary>
	private static void Expire( SafeguardPickupEntry entry, string reason )
	{
		if ( !Alive( entry ) || !Due( entry ) ) return;
		try { entry.Hooks?.Expire( reason ); }
		catch ( Exception e )
		{
			entry.RetryAt = RealTime.Now + 30;
			Log.Warning( $"[safeguard.physics] kept pickup {entry.Root.Name} ({entry.Kind}), its expiry record failed: {e.Message}" );
			return;
		}
		if ( !Alive( entry ) ) return;
		Log.Info( $"[safeguard.physics] removed pickup {entry.Root.Name} ({entry.Kind}): {reason}" );
		entry.Root.Destroy();
	}

	private static bool Due( SafeguardPickupEntry entry ) => RealTime.Now >= entry.RetryAt;

	private static bool Alive( SafeguardPickupEntry entry ) => entry.Root.IsValid() && !entry.Root.IsDestroyed;

	private static bool Near( SafeguardPickupEntry a, SafeguardPickupEntry b, int radius ) =>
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
