using System.Text.Json.Nodes;

/// <summary>Parsed IDs obey the same reference and exclusion rules as in-memory IDs.</summary>
public static class BlueprintParsedReferencePolicyTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 6 );
		try
		{
			var outside = world.Prop( Vector3.Zero );
			var external = outside.Id.ToString().ToUpperInvariant();
			var padded = " " + external;
			var terminated = external + "\0";
			var data = new JsonObject
			{
				["Direct"] = external,
				["External"] = new JsonObject { ["_type"] = "gameobject", ["go"] = external },
				["IdValue"] = external,
				["Model"] = new JsonObject { ["Id"] = external, ["Path"] = "asset.vmdl" },
				["Padded"] = padded,
				["Terminated"] = terminated
			};
			var held = JsonNode.Parse( data.ToJsonString() ).AsObject();
			var original = held.ToJsonString();
			var copy = held.DeepClone().AsObject();
			var scene = new BlueprintSceneIds( Game.ActiveScene );
			BlueprintSanitizer.Rewrite( copy, new Dictionary<string, Guid>(), scene );

			check.Equal( Guid.Empty, copy["Direct"].GetValue<Guid>(), "external scalar is cleared to a typed empty id" );
			check.True( copy.ContainsKey( "External" ) && copy["External"] is null, "external wrapper is nulled as a slot" );
			check.Equal( external, copy["IdValue"].GetValue<string>(), "prefab id keeps its original text" );
			check.Equal( external, copy["Model"]["Id"].GetValue<string>(), "resource id keeps its original text" );
			check.Equal( padded, copy["Padded"].GetValue<string>(), "leading whitespace is not accepted as an id" );
			check.Equal( terminated, copy["Terminated"].GetValue<string>(), "escaped trailing NUL is not accepted as an id" );
			check.Equal( 1, scene.Walks, "external lookups share one snapshot" );
			check.Equal( original, held.ToJsonString(), "rewrite leaves the parsed source unchanged" );
		}
		finally { world.Clean(); }
		return check.Result();
	}
}
