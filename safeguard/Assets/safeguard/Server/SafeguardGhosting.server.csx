/// <summary>Player contacts and held roots determine when a prop may become solid again.</summary>
public sealed class SafeguardGhosting
{
	private readonly Dictionary<GameObject, List<Player>> touching = new();
	private readonly Dictionary<GameObject, Player> standing = new();
	private readonly List<Player> players = new();
	private readonly HashSet<GameObject> fixtureContacts = new();
	private readonly HashSet<GameObject> heldRoots = new();
	private readonly List<Physgun> physguns = new();

	public void Collect( Scene scene, List<SafeguardPropSafety> tracked, SafeguardFixtures fixtures, SafeguardPhysicsRules current )
	{
		CollectPlayers( scene );
		CollectHeld( scene, tracked );
		if ( current.FixturesOn && current.AntiPush ) fixtures.CollectFixtureContacts( scene, fixtureContacts );
		else fixtureContacts.Clear();
	}

	private void CollectPlayers( Scene scene )
	{
		players.Clear();
		touching.Clear();
		standing.Clear();
		foreach ( var player in scene.GetAllComponents<Player>() )
		{
			if ( !player.IsValid() || player.GameObject.IsDestroyed || player.Health <= 0 ) continue;
			players.Add( player );

			foreach ( var go in scene.FindInPhysics( PlayerBox( player, 2f ) ) )
			{
				if ( !go.IsValid() ) continue;
				var root = go.Root;
				if ( root == player.GameObject.Root || root.GetComponent<SafeguardPropSafety>( true ) is null ) continue;
				if ( !touching.TryGetValue( root, out var list ) ) touching[root] = list = new List<Player>();
				if ( !list.Contains( player ) ) list.Add( player );
			}

			var ground = player.Controller?.GroundObject;
			if ( ground.IsValid() && ground.Root.Components.Get<SafeguardPropSafety>() is not null )
				standing[ground.Root] = player;
		}
	}

	/// <summary>
	/// Roots a player holds right now, from Sandbox's synced grab state. The physgun and carry events reach only the
	/// machine that simulates the prop, so the host also asks every physgun and carry directly.
	/// </summary>
	private void CollectHeld( Scene scene, List<SafeguardPropSafety> tracked )
	{
		heldRoots.Clear();
		physguns.Clear();
		foreach ( var carry in scene.GetAllComponents<PlayerCarry>() )
		{
			if ( carry.IsValid() && carry.Held.IsValid() ) heldRoots.Add( carry.Held.Root );
		}
		foreach ( var physgun in scene.GetAllComponents<Physgun>() )
		{
			if ( physgun.IsValid() && physgun.Active ) physguns.Add( physgun );
		}
		if ( physguns.Count == 0 ) return;
		foreach ( var safety in tracked )
		{
			if ( !safety.IsValid() ) continue;
			var root = safety.GameObject;
			foreach ( var physgun in physguns )
			{
				if ( !physgun.IsGrabbing( root ) ) continue;
				heldRoots.Add( root );
				break;
			}
		}
	}

	public static BBox PlayerBox( Player player, float margin )
	{
		var controller = player.Controller;
		var radius = (controller?.BodyRadius ?? 16f) + margin;
		var height = (controller?.CurrentHeight ?? 72f) + margin;
		var origin = player.WorldPosition;
		return new BBox( origin + new Vector3( -radius, -radius, -margin ), origin + new Vector3( radius, radius, height ) );
	}

	public void Evaluate( SafeguardPropSafety safety, SafeguardPhysicsRules current )
	{
		safety.ForgetStaleHolders();
		safety.HeldBySync = heldRoots.Contains( safety.GameObject );
		var root = safety.GameObject;
		var inside = touching.ContainsKey( root );
		var againstFixture = fixtureContacts.Contains( root );
		var vehicle = SafeguardBodies.DrivenVehicle( root );
		var speed = SafeguardBodies.Speed( root );
		string reason = null;

		if ( current.Ghosting && current.GhostOnSpawn && safety.SpawnCheck && inside ) reason = "spawned inside a player";
		safety.SpawnCheck = false;

		if ( reason is null && safety.Held && current.Ghosting && current.GhostHeld && NearPlayer( root, current.GhostHeldRadius ) )
			reason = "held near a player";
		if ( reason is null && !vehicle && current.AntiPush && inside && speed > current.PushSpeed )
			reason = "pushing a player";
		if ( reason is null && !vehicle && againstFixture && SafeguardBodies.HorizontalSpeed( root ) > current.PushSpeed )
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

	public static void SetGhost( SafeguardPropSafety safety, bool ghost, string reason )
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

	private static void SetTag( GameObject go, bool on ) => SafeguardPhysicsTags.SetTag( go, SafeguardPhysicsTags.GhostTag(), on );

	public static void ReleaseProp( GameObject root )
	{
		var state = root.GetComponent<SafeguardPropSafety>( true );
		if ( !state.IsValid() ) return;
		if ( state.Ghosted ) SetGhost( state, false, null );
		state.Destroy();
	}
}
