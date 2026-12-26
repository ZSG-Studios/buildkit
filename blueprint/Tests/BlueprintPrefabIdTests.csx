using System.Text.Json.Nodes;

/// <summary>
/// A prefab instance keeps its objects' ids in a lookup, not under "__guid". A paste gives those fresh ids
/// too, or the engine finds them taken by the original.
/// </summary>
public static class BlueprintPrefabIdTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var inside = Guid.NewGuid();
		var key = Guid.NewGuid().ToString();
		var data = JsonNode.Parse( $"[{{\"__guid\":\"{Guid.NewGuid()}\",\"__PrefabIdToInstanceId\":{{\"{key}\":\"{inside}\"}},\"Target\":\"{inside}\"}}]" ).AsArray();

		var ids = BlueprintSanitizer.CollectIds( data );
		check.True( ids.Count == 2 && ids.Contains( inside.ToString() ), "the lookup's instance ids are the paste's own" );
		check.True( BlueprintClusters.Find( data ).Ids.Contains( inside.ToString() ), "the walk finds them too" );

		var map = BlueprintSanitizer.FreshIds( ids );
		BlueprintSanitizer.Rewrite( data, map, new BlueprintSceneIds( Game.ActiveScene ) );
		var lookup = data[0]["__PrefabIdToInstanceId"].AsObject();
		var fresh = map[inside.ToString()];
		check.True( lookup.Count == 1 && lookup[key].GetValue<Guid>() == fresh, "the lookup gets the fresh id under the same prefab id" );
		check.Equal( fresh, data[0]["Target"].GetValue<Guid>(), "a reference to it follows" );
		return check.Result();
	}
}
