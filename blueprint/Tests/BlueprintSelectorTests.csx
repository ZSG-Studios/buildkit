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
