/// <summary>Exercise synchronous teardown with temporary services and no scene steps.</summary>
public static class CircuitSceneReleaseTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var host = CircuitSystem.State();
		var registry = CircuitWireRegistry.State();
		var savedRunner = host.Runner;
		var savedDrawer = registry.Drawer;
		var made = new List<GameObject>();
		try
		{
			var old = StandIn( made, "circuit_test_departing" );
			var next = StandIn( made, "circuit_test_replacement" );
			var departing = old.AddComponent<CircuitTickRunner>();
			var oldDrawer = old.AddComponent<CircuitWireDrawer>();
			var replacement = next.AddComponent<CircuitTickRunner>();
			var nextDrawer = next.AddComponent<CircuitWireDrawer>();

			// Keep the dictionaries so the checks never read a destroyed component.
			var oldPlayers = departing.Players;
			var nextPlayers = replacement.Players;
			var key = Guid.NewGuid();
			oldPlayers[key] = old;
			nextPlayers[key] = next;
			host.Runner = departing;
			registry.Drawer = oldDrawer;
			host.Runner = replacement;
			registry.Drawer = nextDrawer;
			old.DestroyImmediate();

			check.True( host.Runner == replacement && replacement.IsValid(), "the replacement runner stays installed" );
			check.True( registry.Drawer == nextDrawer && nextDrawer.IsValid(), "the replacement drawer stays installed" );
			check.Equal( 0, oldPlayers.Count, "the departing runner releases its own pawn references" );
			check.True( nextPlayers.TryGetValue( key, out var found ) && found == next, "the replacement keeps its own pawn cache" );

			next.DestroyImmediate();
			check.True( host.Runner is null, "the registered runner releases its static reference" );
			check.True( registry.Drawer is null, "the registered drawer releases its static reference" );
			check.Equal( 0, nextPlayers.Count, "the final runner releases its pawn references" );
		}
		finally
		{
			host.Runner = savedRunner;
			registry.Drawer = savedDrawer;
			foreach ( var root in made )
			{
				if ( root.IsValid() && !root.IsDestroyed ) root.DestroyImmediate();
			}
		}
		return check.Result();
	}

	static GameObject StandIn( List<GameObject> made, string name )
	{
		var root = new GameObject( true, name );
		made.Add( root );
		root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		return root;
	}
}
