namespace Buildkit.Safeguard;

// City fixtures: business NPCs (clerk, doctor, teller...), store counters and shelves placed by code or staff.
// Opt in with the networked tag FixtureTag on the root (in the prefab's tags, or SafeguardPhysics.Protect on the host);
// nothing in this module needs editing for a new kind. See the Safeguard host API, and
// Physics.md, ProtectFixtures.
public sealed partial class SafeguardPhysics
{
	/// <summary>
	/// Networked tag on a city fixture's root: it takes no damage, players cannot grab it with the physgun, props that
	/// push into it are ghosted against it, and prop safety never freezes, caps or removes it.
	/// </summary>
	public static string FixtureTag => Tags.Fixture;

	/// <summary>Sandbox's own physgun refusal tag (Physgun.AllowsGrab), set on a fixture's root and colliders.</summary>
	private const string NoPhysgunTag = "physgun_disabled";

	private readonly List<GameObject> fixtures = new();
	private readonly HashSet<GameObject> noGrabTagged = new();
	private RealTimeSince sinceFixtures = 10;

	/// <summary>True when <paramref name="go"/>'s root is a city fixture (any machine).</summary>
	public static bool IsFixture( GameObject go ) => go.IsValid() && go.Root.Tags.Has( FixtureTag );

	/// <summary>
	/// Host: make <paramref name="go"/>'s root a city fixture (adds <see cref="FixtureTag"/>; the rest follows within half
	/// a second, and at once here). Same as putting the tag in the prefab. Safe to call again, before or after NetworkSpawn.
	/// </summary>
	public static bool Protect( GameObject go )
	{
		if ( !Networking.IsHost || !go.IsValid() || go.IsDestroyed || go.Scene != Game.ActiveScene ) return false;
		var root = go.Root;
		if ( IsPlayerRoot( root ) ) return false;
		root.Tags.Add( FixtureTag );
		if ( root.Components.Get<SafeguardProp>() is { } previous )
		{
			if ( previous.Ghosted ) SetGhost( previous, false, null );
			previous.Destroy();
		}
		if ( Current is { } system && root.Scene == system.Scene )
		{
			system.ApplyFixture( root, rules.FixturesOn );
			if ( !system.fixtures.Contains( root ) ) system.fixtures.Add( root );
		}
		return true;
	}

	/// <summary>Host: a fixture's grab refusal follows the rules. Only tags this module added are ever removed.</summary>
	private void ApplyFixture( GameObject root, bool on )
	{
		foreach ( var go in FixtureParts( root ) )
		{
			if ( on && !go.Tags.Has( NoPhysgunTag ) )
			{
				go.Tags.Add( NoPhysgunTag );
				noGrabTagged.Add( go );
			}
			else if ( !on && noGrabTagged.Remove( go ) ) go.Tags.Remove( NoPhysgunTag );
			// The push rule (safeguard_fixture x safeguard_ghost) must see the tag on the collider's own object.
			if ( go != root ) SetTag( go, FixtureTag, true );
		}
	}

	private static IEnumerable<GameObject> FixtureParts( GameObject root )
	{
		yield return root;
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
			if ( collider.GameObject != root ) yield return collider.GameObject;
	}

	/// <summary>Host, twice a second: find fixtures (tagged in a prefab or by Protect) and keep their grab refusal current.</summary>
	private void FixtureTick( SafeguardPhysicsRules current )
	{
		if ( sinceFixtures < 0.5f ) return;
		sinceFixtures = 0;
		fixtures.Clear();
		var on = current.FixturesOn;
		foreach ( var go in Scene.FindAllWithTag( FixtureTag ) )
		{
			if ( !go.IsValid() || go.IsDestroyed ) continue;
			var root = go.Root;
			if ( fixtures.Contains( root ) || !root.Tags.Has( FixtureTag ) ) continue;
			fixtures.Add( root );
			root.Components.Get<SafeguardProp>()?.Destroy();
			ApplyFixture( root, on );
		}
		noGrabTagged.RemoveWhere( x => !x.IsValid() || x.IsDestroyed );
	}

	/// <summary>Host: player-made props touching a fixture this tick (for anti-push).</summary>
	private void CollectFixtureContacts( HashSet<GameObject> into )
	{
		into.Clear();
		foreach ( var root in fixtures )
		{
			if ( !root.IsValid() || root.IsDestroyed ) continue;
			foreach ( var go in Scene.FindInPhysics( root.GetBounds().Grow( 2f ) ) )
			{
				if ( !go.IsValid() ) continue;
				var other = go.Root;
				if ( other != root && other.Components.Get<SafeguardProp>() is not null ) into.Add( other );
			}
		}
	}

	/// <summary>
	/// Networked tag on a vehicle closing in on a fixture: it passes through fixtures only (safeguard_fixture x this = Ignore),
	/// so a car can't shove a clerk or a counter, while it still hits players, props and the world as before.
	/// </summary>
	public static string VehicleGhostTag => Tags.FixturePass;

	/// <summary>How far (units) around a fixture a moving vehicle starts passing through it: about 0.1 s at speed.</summary>
	private const float VehicleReach = 96f;

	private readonly Dictionary<GameObject, RealTimeSince> vehicleGhosts = new();
	private readonly HashSet<GameObject> vehiclesNear = new();
	private readonly List<GameObject> vehicleRelease = new();

	/// <summary>Host, every fixed tick: vehicles (driven or rolling) moving near a fixture pass through it.</summary>
	private void VehicleFixtureTick( SafeguardPhysicsRules current )
	{
		vehiclesNear.Clear();
		if ( current.FixturesOn )
		{
			foreach ( var root in fixtures )
			{
				if ( !root.IsValid() || root.IsDestroyed ) continue;
				foreach ( var go in Scene.FindInPhysics( root.GetBounds().Grow( VehicleReach ) ) )
				{
					if ( !go.IsValid() ) continue;
					var other = go.Root;
					if ( other == root || vehiclesNear.Contains( other ) || !IsVehicle( other ) ) continue;
					vehiclesNear.Add( other );
					if ( HorizontalSpeed( other ) <= current.PushSpeed && !vehicleGhosts.ContainsKey( other ) ) continue;
					if ( !vehicleGhosts.ContainsKey( other ) )
					{
						SetVehicleGhost( other, true );
						Report( $"vehicle:{other.Id}", $"{other.Name} passes through city fixture {root.Name} instead of pushing it" );
					}
					vehicleGhosts[other] = 0;
				}
			}
		}

		// Solid again once it is clear of every fixture for a moment (never while still overlapping one).
		vehicleRelease.Clear();
		foreach ( var (vehicle, since) in vehicleGhosts )
		{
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
		SetTag( root, VehicleGhostTag, on );
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( collider.GameObject != root ) SetTag( collider.GameObject, VehicleGhostTag, on );
		}
	}
}
