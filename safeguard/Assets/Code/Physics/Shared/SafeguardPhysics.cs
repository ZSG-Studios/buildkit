using Sandbox.Physics;

namespace Buildkit.Safeguard;

/// <summary>
/// Prop safety, a core system: anti prop-kill, ghosting, anti push/surf/climb and physics guards, all from our side of
/// Sandbox (no Sandbox edits). Policy and decisions run only on the host; every machine keeps the ghost collision rule
/// and the ghost look, because player movement is predicted on the owner. See the Safeguard host API.
/// </summary>
public sealed partial class SafeguardPhysics : GameObjectSystem<SafeguardPhysics>, Global.ISpawnEvents
{
	/// <summary>Networked tag on a ghosted root and its colliders: players pass through it, everything else still hits it.</summary>
	public static string GhostTag => Tags.Ghost;

	/// <summary>How opaque a ghosted prop is drawn (on every machine).</summary>
	public static float GhostOpacity => Tags.Opacity;

	/// <summary>Player body tags that pass through ghosted props. Never "solid": the prop must still hit the world.</summary>
	private static string[] playerTags = ["player", "playercontroller"];
	private static bool tagsLocked;
	public static SafeguardPhysicsTags Tags { get; private set; } = new();

	/// <summary>Configure on each peer before creating the first scene.</summary>
	public static bool ConfigureTags( SafeguardPhysicsTags tags )
	{
		if ( tagsLocked || tags is null || !tags.Valid() ) return false;
		Tags = tags;
		playerTags = [tags.Player, tags.Controller];
		tagsLocked = true;
		return true;
	}

	private static SafeguardPhysicsRules rules = SafeguardPhysicsRules.Defaults;

	/// <summary>The active rules (defaults until the dedicated host reads safeguard/physics-safety.json).</summary>
	public static SafeguardPhysicsRules Rules => rules;

	/// <summary>Host: publish a complete, validated set of rules.</summary>
	internal static void Apply( SafeguardPhysicsRules next ) => rules = next ?? SafeguardPhysicsRules.Defaults;

	private readonly List<SafeguardProp> tracked = new();
	private readonly Dictionary<GameObject, List<Player>> touching = new();
	private readonly Dictionary<GameObject, Player> standing = new();
	private readonly List<Player> players = new();
	private readonly HashSet<GameObject> fixtureContacts = new();
	private readonly HashSet<GameObject> heldRoots = new();
	private readonly List<Physgun> physguns = new();
	private readonly HashSet<ModelRenderer> ghostLook = new();
	private readonly List<ModelRenderer> unghostLook = new();
	private RealTimeSince sinceAdopt = 10, sinceRulesCheck = 10;
	private long order;

	public SafeguardPhysics( Scene scene ) : base( scene )
	{
		tagsLocked = true;
		Listen( Stage.FinishFixedUpdate, 10, HostFixedTick, "Safeguard prop safety" );
		Listen( Stage.FinishUpdate, 10, EveryFrame, "Safeguard prop ghost look" );
	}

	/// <summary>True when <paramref name="go"/>'s root is a ghosted prop (any machine).</summary>
	public static bool IsGhosted( GameObject go ) => go.IsValid() && go.Root.Tags.Has( GhostTag );

	void Global.ISpawnEvents.OnPostSpawn( Global.ISpawnEvents.PostSpawnData e )
	{
		if ( !Networking.IsHost || e?.Objects is null ) return;
		foreach ( var go in e.Objects ) TrackNow( go );
	}

	/// <summary>
	/// Host: put a physics object that was not spawned through Sandbox's spawner (a code-placed prop, a shelf that is not
	/// a fixture) under prop safety at once, ghosted if it overlaps a player. Owned roots are found on their own within
	/// half a second; call this to close that gap. Returns false for players, weapons, pickups, fixtures and objects
	/// without a Rigidbody.
	/// </summary>
	public static bool Track( GameObject go ) =>
		Networking.IsHost && Current is { } system && go.IsValid() && go.Scene == system.Scene && system.TrackNow( go );

	private bool TrackNow( GameObject go )
	{
		if ( !go.IsValid() || Adopt( go.Root ) is not { } safety ) return false;
		var current = rules;
		if ( !(current.Enabled && current.Ghosting && current.GhostOnSpawn) || safety.Ghosted ) return true;
		// Ghost in the same frame, before the first physics step can shove a player; the next tick unghosts
		// it again if its real shape turns out to be clear of everyone.
		var bounds = go.Root.GetBounds();
		foreach ( var player in Scene.GetAllComponents<Player>() )
		{
			if ( !player.IsValid() || player.Health <= 0 || !PlayerBox( player, 2f ).Overlaps( bounds ) ) continue;
			SetGhost( safety, true, "spawned inside a player" );
			break;
		}
		return true;
	}

	private static bool IsPlayerRoot( GameObject root ) =>
		root.Tags.Has( "player" ) || (Tags.Player != "player" && root.Tags.Has( Tags.Player ));

	private SafeguardProp Adopt( GameObject root )
	{
		if ( !root.IsValid() || root.IsDestroyed || IsPlayerRoot( root ) || IsWeapon( root ) ) return null;
		if ( root.Tags.Has( PickupTag ) || pickups.Any( x => x.Root == root ) ) return null;
		if ( root.Tags.Has( FixtureTag ) ) return null;
		if ( root.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) is null ) return null;
		var safety = root.Components.Get<SafeguardProp>();
		if ( IsCityRoot( root ) )
		{
			// Locked after it was adopted (map props at startup): hand it back to the city as it was.
			if ( safety is not null )
			{
				if ( safety.Ghosted ) SetGhost( safety, false, null );
				safety.Destroy();
			}
			return null;
		}
		if ( safety is not null ) return safety;
		safety = root.Components.Create<SafeguardProp>();
		safety.Order = ++order;
		safety.SinceAdopted = 0;
		// Copied from a ghosted original (duplicator, save): judged afresh like a new spawn.
		if ( root.Tags.Has( GhostTag ) ) safety.Ghosted = true;
		return safety;
	}

	/// <summary>Optional host predicate for map objects that carry a synthetic owner. Register per scene.</summary>
	public Func<GameObject, bool> IsMapFixture { get; set; }

	private static bool IsCityRoot( GameObject root ) =>
		root is not null && (Current?.IsMapFixture?.Invoke( root ) ?? root.Tags.Has( "safeguard_city" ));

	private void AdoptOwned()
	{
		if ( sinceAdopt < 0.5f ) return;
		sinceAdopt = 0;
		foreach ( var ownable in Scene.GetAllComponents<Ownable>() )
		{
			if ( ownable.IsValid() && ownable.GameObject.IsRoot ) Adopt( ownable.GameObject );
		}
	}

	private void HostFixedTick()
	{
		if ( !Networking.IsHost || Scene is null || Scene.IsDestroyed || Scene.IsEditor ) return;
		var current = rules;
		PickupTick( current );
		FixtureTick( current );
		VehicleFixtureTick( current );
		AdoptOwned();
		CollectTracked();

		if ( !current.Enabled )
		{
			foreach ( var safety in tracked )
				if ( safety.Ghosted ) SetGhost( safety, false, null );
			return;
		}

		CollectPlayers();
		CollectHeld();
		if ( current.FixturesOn && current.AntiPush ) CollectFixtureContacts( fixtureContacts );
		else fixtureContacts.Clear();
		foreach ( var safety in tracked )
		{
			safety.ForgetStaleHolders();
			safety.HeldBySync = heldRoots.Contains( safety.GameObject );
			Evaluate( safety, current );
			if ( current.ThrowOn ) LimitThrow( safety, current );
		}
		if ( current.GuardsOn ) Guard( current );
	}

	private void CollectTracked()
	{
		tracked.Clear();
		foreach ( var safety in Scene.GetAllComponents<SafeguardProp>() )
		{
			if ( safety.IsValid() && !safety.GameObject.IsDestroyed ) tracked.Add( safety );
		}
	}

	private void CollectPlayers()
	{
		players.Clear();
		touching.Clear();
		standing.Clear();
		foreach ( var player in Scene.GetAllComponents<Player>() )
		{
			if ( !player.IsValid() || player.GameObject.IsDestroyed || player.Health <= 0 ) continue;
			players.Add( player );

			foreach ( var go in Scene.FindInPhysics( PlayerBox( player, 2f ) ) )
			{
				if ( !go.IsValid() ) continue;
				var root = go.Root;
				if ( root == player.GameObject.Root || root.Components.Get<SafeguardProp>() is null ) continue;
				if ( !touching.TryGetValue( root, out var list ) ) touching[root] = list = new List<Player>();
				if ( !list.Contains( player ) ) list.Add( player );
			}

			var ground = player.Controller?.GroundObject;
			if ( ground.IsValid() && ground.Root.Components.Get<SafeguardProp>() is not null )
				standing[ground.Root] = player;
		}
	}

	/// <summary>
	/// Roots a player holds right now, from Sandbox's synced grab state. The physgun and carry events reach only the
	/// machine that simulates the prop, so the host also asks every physgun and carry directly.
	/// </summary>
	private void CollectHeld()
	{
		heldRoots.Clear();
		physguns.Clear();
		foreach ( var carry in Scene.GetAllComponents<PlayerCarry>() )
		{
			if ( carry.IsValid() && carry.Held.IsValid() ) heldRoots.Add( carry.Held.Root );
		}
		foreach ( var physgun in Scene.GetAllComponents<Physgun>() )
		{
			if ( physgun.IsValid() && physgun.Active ) physguns.Add( physgun );
		}
		if ( physguns.Count == 0 ) return;
		foreach ( var safety in tracked )
		{
			var root = safety.GameObject;
			foreach ( var physgun in physguns )
			{
				if ( !physgun.IsGrabbing( root ) ) continue;
				heldRoots.Add( root );
				break;
			}
		}
	}

	private static BBox PlayerBox( Player player, float margin )
	{
		var controller = player.Controller;
		var radius = (controller?.BodyRadius ?? 16f) + margin;
		var height = (controller?.CurrentHeight ?? 72f) + margin;
		var origin = player.WorldPosition;
		return new BBox( origin + new Vector3( -radius, -radius, -margin ), origin + new Vector3( radius, radius, height ) );
	}

	private void Evaluate( SafeguardProp safety, SafeguardPhysicsRules current )
	{
		var root = safety.GameObject;
		var inside = touching.ContainsKey( root );
		var againstFixture = fixtureContacts.Contains( root );
		var vehicle = DrivenVehicle( root );
		var speed = Speed( root );
		string reason = null;

		if ( current.Ghosting && current.GhostOnSpawn && safety.SpawnCheck && inside ) reason = "spawned inside a player";
		safety.SpawnCheck = false;

		if ( reason is null && safety.Held && current.Ghosting && current.GhostHeld && NearPlayer( root, current.GhostHeldRadius ) )
			reason = "held near a player";
		if ( reason is null && !vehicle && current.AntiPush && inside && speed > current.PushSpeed )
			reason = "pushing a player";
		if ( reason is null && !vehicle && againstFixture && HorizontalSpeed( root ) > current.PushSpeed )
			reason = "pushing a city fixture";
		if ( reason is null && standing.ContainsKey( root ) )
		{
			if ( current.AntiClimb && safety.Held ) reason = "held under a player";
			else if ( !vehicle && current.AntiSurf && speed > current.SurfSpeed ) reason = "moving under a player";
		}

		if ( reason is not null )
		{
			if ( !safety.Ghosted ) SetGhost( safety, true, reason );
			else safety.SinceGhosted = 0;
			return;
		}

		// Unghost only when nobody is inside it, never under a player, and not flickering.
		if ( safety.Ghosted && !inside && !againstFixture && !standing.ContainsKey( root ) && safety.SinceGhosted > 0.3f )
			SetGhost( safety, false, null );
	}

	private bool NearPlayer( GameObject root, int radius )
	{
		if ( radius <= 0 ) return true;
		var bounds = root.GetBounds();
		var reach = radius + bounds.Size.Length * 0.5f;
		foreach ( var player in players )
		{
			if ( player.WorldPosition.Distance( bounds.Center ) <= reach ) return true;
		}
		return false;
	}

	/// <summary>A Sandbox vehicle with someone in the seat drives on its own rules (it may hit players when allowed).</summary>
	private static bool DrivenVehicle( GameObject root ) =>
		root.Components.Get<FourWheelVehicle>( FindMode.EverythingInSelfAndDescendants ) is IDamageBlame { Player: not null };

	private static float Speed( GameObject root )
	{
		var speed = 0f;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( body.MotionEnabled ) speed = MathF.Max( speed, body.Velocity.Length );
		}
		return speed;
	}

	/// <summary>Sideways speed only: a prop dropped onto a counter is not pushing it.</summary>
	private static float HorizontalSpeed( GameObject root )
	{
		var speed = 0f;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( body.MotionEnabled ) speed = MathF.Max( speed, body.Velocity.WithZ( 0 ).Length );
		}
		return speed;
	}

	private static void SetGhost( SafeguardProp safety, bool ghost, string reason )
	{
		safety.Ghosted = ghost;
		safety.GhostReason = reason;
		safety.SinceGhosted = 0;
		var root = safety.GameObject;
		SetTag( root, ghost );
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( collider.GameObject != root ) SetTag( collider.GameObject, ghost );
		}
	}

	private static void SetTag( GameObject go, bool on ) => SetTag( go, GhostTag, on );

	private static void SetTag( GameObject go, string tag, bool on )
	{
		if ( on ) go.Tags.Add( tag );
		else go.Tags.Remove( tag );
	}

	/// <summary>Every machine: the ghost collision rule and the translucent look.</summary>
	private void EveryFrame()
	{
		if ( Scene is null || Scene.IsDestroyed || Scene.IsEditor ) return;
		EnsureCollisionRule();
		UpdateGhostLook();
		if ( Networking.IsHost && rules.GuardsOn ) LagGuard( rules );
	}

	private void EnsureCollisionRule()
	{
		if ( !Tags.CollisionEnabled || sinceRulesCheck < 1f ) return;
		sinceRulesCheck = 0;
		var world = Scene.PhysicsWorld;
		if ( world is null || !world.IsValid ) return;
		var current = world.CollisionRules;
		if ( current is null ) return;

		var missing = world.GetCollisionRule( PickupTag, PickupTag ) != CollisionRules.Result.Ignore
			|| world.GetCollisionRule( FixtureTag, GhostTag ) != CollisionRules.Result.Ignore
			|| world.GetCollisionRule( FixtureTag, VehicleGhostTag ) != CollisionRules.Result.Ignore;
		foreach ( var tag in playerTags )
		{
			if ( world.GetCollisionRule( tag, GhostTag ) != CollisionRules.Result.Ignore ) missing = true;
			if ( world.GetCollisionRule( tag, PickupTag ) != CollisionRules.Result.Trigger ) missing = true;
		}
		if ( !missing ) return;

		var next = new CollisionRules
		{
			Defaults = new Dictionary<string, CollisionRules.Result>( current.Defaults ?? new() ),
			Pairs = new Dictionary<CollisionRules.Pair, CollisionRules.Result>( current.Pairs ?? new() ),
		};
		foreach ( var tag in playerTags )
		{
			next.Pairs[new CollisionRules.Pair( tag, GhostTag )] = CollisionRules.Result.Ignore;
			// Players walk through pickups but still touch them, so a pickup can be collected by its trigger.
			next.Pairs[new CollisionRules.Pair( tag, PickupTag )] = CollisionRules.Result.Trigger;
		}
		// Pickups never stack on or shove each other; they still land on the world and on props.
		next.Pairs[new CollisionRules.Pair( PickupTag, PickupTag )] = CollisionRules.Result.Ignore;
		// A prop ghosted for pushing a fixture slides through it; fixtures still stand on the world and block players.
		next.Pairs[new CollisionRules.Pair( FixtureTag, GhostTag )] = CollisionRules.Result.Ignore;
		// A vehicle closing in on a fixture passes through it only; it still hits players, props and the world.
		next.Pairs[new CollisionRules.Pair( FixtureTag, VehicleGhostTag )] = CollisionRules.Result.Ignore;
		world.CollisionRules = next;
	}

	private void UpdateGhostLook()
	{
		unghostLook.Clear();
		unghostLook.AddRange( ghostLook );
		foreach ( var go in Scene.FindAllWithTag( GhostTag ) )
		{
			if ( !go.IsValid() ) continue;
			foreach ( var renderer in go.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
			{
				if ( renderer.SceneObject is not { } sceneObject ) continue;
				// The SceneObject tint only: never the saved, synced or copied Tint property.
				var tint = renderer.Tint;
				sceneObject.ColorTint = tint.WithAlpha( tint.a * GhostOpacity );
				ghostLook.Add( renderer );
				unghostLook.Remove( renderer );
			}
		}
		foreach ( var renderer in unghostLook )
		{
			ghostLook.Remove( renderer );
			if ( renderer.IsValid() && renderer.SceneObject is { } sceneObject ) sceneObject.ColorTint = renderer.Tint;
		}
	}
}
