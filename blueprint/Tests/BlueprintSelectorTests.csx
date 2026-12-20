/// <summary>
/// Connected selection follows welds and wires; area selection takes spawned roots whose origin is in
/// the box, optionally with what's connected to them, and skips loose map objects, players,
/// inaccessible objects and blocked components.
/// </summary>
public static class BlueprintSelectorTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 4 );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var welded = world.Prop( new Vector3( 60f, 0f, 0f ) );
			var wired = world.Prop( new Vector3( 0f, 60f, 0f ) );
			var far = world.Prop( new Vector3( 0f, 400f, 0f ) );
			var alone = world.Prop( new Vector3( -60f, 0f, 0f ) );
			var loose = world.Loose( new Vector3( 0f, -60f, 0f ) );
			world.Weld( a, welded );
			world.Link( a, wired );
			world.Link( wired, far );

			System.Func<GameObject, bool> all = ( GameObject go ) => true;

			var connected = BlueprintSelector.Connected( a, all );
			check.Equal( 4, connected.Count, "connected takes the weld and wire chain" );
			check.True( connected.Contains( a ) && connected.Contains( welded ) && connected.Contains( wired ) && connected.Contains( far ), "connected takes each linked root" );
			check.True( !connected.Contains( alone ), "connected leaves unconnected props" );

			var fromChild = BlueprintSelector.Connected( a.Children.First(), all );
			check.Equal( 4, fromChild.Count, "aiming at a child selects from its root" );

			var noFar = BlueprintSelector.Connected( a, ( GameObject go ) => go != far );
			check.True( !noFar.Contains( far ), "objects the caller can't access are left out" );

			var box = BlueprintSelector.AreaBox( world.Base, 200f, 4096f );
			var area = BlueprintSelector.Area( Game.ActiveScene, box, false, all );
			check.True( area.Contains( a ) && area.Contains( welded ) && area.Contains( wired ) && area.Contains( alone ), "area takes the props in the box" );
			check.True( !area.Contains( far ), "area leaves props outside the box" );
			check.True( !area.Contains( loose ), "area leaves objects with no owner record" );

			var areaConnected = BlueprintSelector.Area( Game.ActiveScene, box, true, all );
			check.True( areaConnected.Contains( far ), "area with connected follows links out of the box" );

			var areaFiltered = BlueprintSelector.Area( Game.ActiveScene, box, false, ( GameObject go ) => go != alone );
			check.True( !areaFiltered.Contains( alone ), "area leaves objects the caller can't access" );

			var blocked = world.Prop( new Vector3( 30f, 30f, 0f ) );
			blocked.AddComponent<SpawnPoint>();
			var areaBlocked = BlueprintSelector.Area( Game.ActiveScene, box, false, all );
			check.True( !areaBlocked.Contains( blocked ), "area leaves objects with blocked components" );

			// Establish scene order before changing eligibility. The first two builder entries
			// exceed a cap of one even though the final blocklist removes the first.
			var offset = new Vector3( 0f, 900f, 0f );
			var isolated = BlueprintSelector.AreaBox( world.Base + offset, 500f, 4096f );
			var candidates = new HashSet<GameObject>();
			for ( var i = 0; i < 7; i++ )
				candidates.Add( world.Prop( offset + new Vector3( (i - 3) * 60f, 0f, 0f ) ) );
			var ordered = BlueprintSelector.Area( Game.ActiveScene, isolated, false, ( GameObject go ) => candidates.Contains( go ) );
			check.Equal( 7, ordered.Count, "the isolated roots begin eligible" );
			if ( ordered.Count == 7 )
			{
				var child = new GameObject( ordered[0], false, "blocked_parent" );
				var nested = new GameObject( child, false, "blocked_grandchild" );
				nested.AddComponent<SpawnPoint>().Enabled = false;
				var capped = BlueprintSelector.Area( Game.ActiveScene, isolated, false, ( GameObject go ) => candidates.Contains( go ), 1 );
				check.True( capped.Count == 1 && capped[0] == ordered[1], "disabled descendants filter after the cap without backfill" );

				new GameObject( ordered[2], false, "player_child" ).Tags.Add( "player" );
				ordered[3].Tags.Add( "world" );
				ordered[4].Flags |= GameObjectFlags.NotSaved;
				var calls = new List<GameObject>();
				var kept = BlueprintSelector.Area( Game.ActiveScene, isolated, false, go =>
				{
					if ( !candidates.Contains( go ) ) return false;
					calls.Add( go );
					return go != ordered[5];
				} );
				check.True( calls.SequenceEqual( new[] { ordered[0], ordered[1], ordered[2], ordered[5], ordered[6] } ),
					"access runs once per spawned root before descendant checks, skipping world and leaving roots" );
				check.True( kept.SequenceEqual( new[] { ordered[1], ordered[6] } ), "only eligible roots remain in scene order" );
			}

			// A selection stops once it is over its cap, so a copy that is too big is refused early.
			var chain = new List<GameObject> { world.Prop( new Vector3( 0f, -300f, 0f ) ) };
			for ( var i = 1; i < 6; i++ )
			{
				chain.Add( world.Prop( new Vector3( 60f * i, -300f, 0f ) ) );
				world.Weld( chain[i - 1], chain[i] );
			}

			check.Equal( 6, BlueprintSelector.Connected( chain[0], all ).Count, "an uncapped selection follows the whole welded chain" );
			check.Equal( 6, BlueprintSelector.Connected( chain[5], all ).Count, "from either end" );
			check.True( BlueprintSelector.Connected( chain[0], all, 2 ).Count <= 3, "a capped one stops just past its cap" );
			var links = BlueprintSelector.JointLinks( Game.ActiveScene );
			check.True( links.TryGetValue( chain[0], out var fromFirst ) && fromFirst.Contains( chain[1] ), "joint links lead from a joint's end" );
			check.True( links.TryGetValue( chain[1], out var fromSecond ) && fromSecond.Contains( chain[0] ), "and back from its body" );
			BlueprintPolicy.Current().MaxObjects = 2;
			check.Equal( "blueprint.refuse.too_many", world.Copy( chain[0] ), "a copy over the limit is refused" );
			BlueprintPolicy.Current().MaxObjects = 500;

			var player = world.Player;
			if ( player.IsValid() )
			{
				var aroundPlayer = BlueprintSelector.AreaBox( player.WorldPosition, 400f, 4096f );
				check.True( !BlueprintSelector.Area( Game.ActiveScene, aroundPlayer, true, all ).Contains( player.GameObject ), "area never takes a player" );
				check.Equal( 0, BlueprintSelector.Connected( player.GameObject, all ).Count, "connected never takes a player" );
			}

			check.Near( 4096f, BlueprintSelector.AreaBox( Vector3.Zero, 1e9f, 4096f ).Size.x, 0.01f, "the box is clamped to the policy" );
			check.Near( 1f, BlueprintSelector.AreaBox( Vector3.Zero, -5f, 4096f ).Size.x, 0.01f, "a negative box is clamped to 1" );
			check.Near( 1f, BlueprintSelector.AreaBox( Vector3.Zero, float.NaN, 4096f ).Size.x, 0.01f, "a NaN box is clamped to 1" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
