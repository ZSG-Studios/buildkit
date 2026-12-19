//
// Host only. A paste raises Sandbox's spawn events with the blueprint as a Duplicator spawner, exactly
// like the Duplicator's own paste, so Sandbox's limits (and any host game listening) see it as a dupe.
//

/// <summary>
/// Sandbox spawn events for pastes.
/// </summary>
public static class BlueprintSpawnEvents
{
	/// <summary>
	/// Asks every spawn listener whether <paramref name="player"/> may paste <paramref name="spawner"/>
	/// at <paramref name="at"/>. A listener that refuses tells the player why itself.
	/// </summary>
	public static bool Allow( Scene scene, DuplicatorSpawner spawner, Transform at, Connection player )
	{
		if ( !scene.IsValid() ) return false;

		var data = new Global.ISpawnEvents.SpawnData { Spawner = spawner, Transform = at, Player = player };
		scene.RunEvent<Global.ISpawnEvents>( ( Global.ISpawnEvents x ) => x.OnSpawn( data ) );
		return !data.Cancelled;
	}

	/// <summary>
	/// Tells every spawn listener the paste created <paramref name="objects"/>, so they count towards
	/// the player's limits.
	/// </summary>
	public static void Spawned( Scene scene, DuplicatorSpawner spawner, Transform at, Connection player, List<GameObject> objects )
	{
		if ( !scene.IsValid() || objects.Count == 0 ) return;

		var data = new Global.ISpawnEvents.PostSpawnData { Spawner = spawner, Transform = at, Player = player, Objects = objects.ToList() };
		scene.RunEvent<Global.ISpawnEvents>( ( Global.ISpawnEvents x ) => x.OnPostSpawn( data ) );
	}
}
