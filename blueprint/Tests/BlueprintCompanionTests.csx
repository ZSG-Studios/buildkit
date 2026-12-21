using System.Text.Json.Nodes;

/// <summary>
/// Sanitizer boundary only. A component record with one empty id is not a confirmed
/// engine wrapper. Preserve its shape but never leave the live external id in it.
/// </summary>
public static class BlueprintCompanionTests
{
	static JsonObject Reference( Guid owner, Guid collider ) => new JsonObject
	{
		["_type"] = "component",
		["component_id"] = collider.ToString(),
		["go"] = owner.ToString(),
		["component_type"] = "BoxCollider"
	};

	public static string Run()
	{
		var check = new BlueprintCheck();
		var outside = new GameObject( true, "blueprint_test_companion28" );
		try
		{
			var collider = outside.AddComponent<BoxCollider>();
			var slots = new JsonArray(
				Reference( Guid.Empty, collider.Id ),
				Reference( outside.Id, Guid.Empty ),
				Reference( outside.Id, collider.Id ) );
			var empty = Guid.Empty.ToString();
			BlueprintSanitizer.Rewrite( slots, new Dictionary<string, Guid>(), new BlueprintSceneIds( Game.ActiveScene ) );

			check.Equal( 3, slots.Count, "array positions preserved" );
			check.True( slots[0] is JsonObject && slots[0]["go"].GetValue<string>() == empty &&
				slots[0]["component_id"].GetValue<Guid>() == Guid.Empty, "empty owner retained and live external component cleared" );
			check.True( slots[1] is JsonObject && slots[1]["component_id"].GetValue<string>() == empty &&
				slots[1]["go"].GetValue<Guid>() == Guid.Empty, "empty component retained and live external owner cleared" );
			check.True( slots[2] is null, "the complete external wrapper clears as a unit" );
			var result = slots.ToJsonString();
			check.True( !result.Contains( outside.Id.ToString() ) && !result.Contains( collider.Id.ToString() ),
				"neither live id survives in any slot" );
		}
		finally
		{
			if ( outside.IsValid() ) outside.DestroyImmediate();
		}
		return check.Result();
	}
}
