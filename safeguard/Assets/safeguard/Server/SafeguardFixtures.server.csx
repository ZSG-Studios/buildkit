/// <summary>Fixture grab protection, contact queries and temporary vehicle pass-through.</summary>
public sealed class SafeguardFixtures
{
	/// <summary>Sandbox's own physgun refusal tag (Physgun.AllowsGrab), set on a fixture's root and colliders.</summary>
	private const string NoPhysgunTag = "physgun_disabled";

	private readonly List<GameObject> fixtures = new();
	private readonly HashSet<GameObject> noGrabTagged = new();
	private RealTimeSince sinceFixtures = 10;
	/// <summary>How far (units) around a fixture a moving vehicle starts passing through it: about 0.1 s at speed.</summary>
	private const float VehicleReach = 96f;

	private readonly Dictionary<GameObject, RealTimeSince> vehicleGhosts = new();
	private readonly HashSet<GameObject> vehiclesNear = new();
	private readonly List<GameObject> vehicleRelease = new();

	public void Stop()
	{
		foreach ( var root in vehicleGhosts.Keys )
			if ( root.IsValid() ) SetVehicleGhost( root, false );
		foreach ( var go in noGrabTagged )
			if ( go.IsValid() ) go.Tags.Remove( NoPhysgunTag );
	}

	public void Tick( Scene scene, SafeguardPhysicsRules current, SafeguardGuardLog log )
	{
		FixtureTick( scene, current );
		VehicleFixtureTick( scene, current, log );
	}

	public bool Protect( Scene scene, GameObject go, SafeguardPhysicsRules rules )
	{
		if ( !Networking.IsHost || !go.IsValid() || go.IsDestroyed || go.Scene != scene ) return false;
		var root = go.Root;
		if ( SafeguardPhysicsTags.IsPlayer( root ) || root.Tags.Has( SafeguardPhysicsTags.PickupTag() ) ) return false;
		SafeguardPhysicsTags.SetTag( root, SafeguardPhysicsTags.FixtureTag(), true );
		SafeguardGhosting.ReleaseProp( root );
		ApplyFixture( root, rules.FixturesOn );
		if ( !fixtures.Contains( root ) ) fixtures.Add( root );
		return true;
	}

	/// <summary>Host: a fixture's grab refusal follows the rules. Only tags this module added are ever removed.</summary>
	private void ApplyFixture( GameObject root, bool on )
	{
		ApplyFixturePart( root, on );
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			var go = collider.GameObject;
			if ( go == root ) continue;
			ApplyFixturePart( go, on );
			SafeguardPhysicsTags.SetTag( go, SafeguardPhysicsTags.FixtureTag(), true );
		}
	}

	private void ApplyFixturePart( GameObject go, bool on )
	{
		if ( on && !go.Tags.Has( NoPhysgunTag ) )
		{
			SafeguardPhysicsTags.SetTag( go, NoPhysgunTag, true );
			noGrabTagged.Add( go );
		}
		else if ( !on && noGrabTagged.Remove( go ) ) SafeguardPhysicsTags.SetTag( go, NoPhysgunTag, false );
	}

	/// <summary>Host, twice a second: find fixtures (tagged in a prefab or by Protect) and keep their grab refusal current.</summary>
	private void FixtureTick( Scene scene, SafeguardPhysicsRules current )
	{
		if ( sinceFixtures < 0.5f ) return;
		sinceFixtures = 0;
		fixtures.Clear();
		var on = current.FixturesOn;
		foreach ( var go in scene.FindAllWithTag( SafeguardPhysicsTags.FixtureTag() ) )
		{
			if ( !go.IsValid() || go.IsDestroyed ) continue;
			var root = go.Root;
			if ( fixtures.Contains( root ) || !root.Tags.Has( SafeguardPhysicsTags.FixtureTag() ) ) continue;
			fixtures.Add( root );
			SafeguardGhosting.ReleaseProp( root );
			ApplyFixture( root, on );
		}
		noGrabTagged.RemoveWhere( x => !x.IsValid() || x.IsDestroyed );
	}

	/// <summary>Host: player-made props touching a fixture this tick (for anti-push).</summary>
	public void CollectFixtureContacts( Scene scene, HashSet<GameObject> into )
	{
		into.Clear();
		foreach ( var root in fixtures )
		{
			if ( !root.IsValid() || root.IsDestroyed ) continue;
			foreach ( var go in scene.FindInPhysics( root.GetBounds().Grow( 2f ) ) )
			{
				if ( !go.IsValid() ) continue;
				var other = go.Root;
				if ( other != root && other.Components.Get<SafeguardPropSafety>() is not null ) into.Add( other );
			}
		}
	}

	/// <summary>Host, every fixed tick: vehicles (driven or rolling) moving near a fixture pass through it.</summary>
	private void VehicleFixtureTick( Scene scene, SafeguardPhysicsRules current, SafeguardGuardLog log )
	{
		vehiclesNear.Clear();
		if ( current.FixturesOn )
		{
			foreach ( var root in fixtures )
			{
				if ( !root.IsValid() || root.IsDestroyed ) continue;
				foreach ( var go in scene.FindInPhysics( root.GetBounds().Grow( VehicleReach ) ) )
				{
					if ( !go.IsValid() ) continue;
					var other = go.Root;
					if ( other == root || vehiclesNear.Contains( other ) || !SafeguardBodies.IsVehicle( other ) ) continue;
					vehiclesNear.Add( other );
					if ( SafeguardBodies.HorizontalSpeed( other ) <= current.PushSpeed && !vehicleGhosts.ContainsKey( other ) ) continue;
					if ( !vehicleGhosts.ContainsKey( other ) )
					{
						SetVehicleGhost( other, true );
						log.Report( $"vehicle:{other.Id}", $"{other.Name} passes through city fixture {root.Name} instead of pushing it" );
					}
					vehicleGhosts[other] = 0;
				}
			}
		}

		// Solid again once it is clear of every fixture for a moment (never while still overlapping one).
		vehicleRelease.Clear();
		foreach ( var vehicle in vehicleGhosts.Keys )
		{
			var since = vehicleGhosts[vehicle];
			if ( !vehicle.IsValid() || vehicle.IsDestroyed ) { vehicleRelease.Add( vehicle ); continue; }
			if ( !current.FixturesOn || (!vehiclesNear.Contains( vehicle ) && since > 0.3f) ) vehicleRelease.Add( vehicle );
		}
		foreach ( var vehicle in vehicleRelease )
		{
			vehicleGhosts.Remove( vehicle );
			if ( vehicle.IsValid() ) SetVehicleGhost( vehicle, false );
		}
	}

	private static void SetVehicleGhost( GameObject root, bool on )
	{
		SafeguardPhysicsTags.SetTag( root, SafeguardPhysicsTags.VehicleGhostTag(), on );
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( collider.GameObject != root ) SafeguardPhysicsTags.SetTag( collider.GameObject, SafeguardPhysicsTags.VehicleGhostTag(), on );
		}
	}
}
