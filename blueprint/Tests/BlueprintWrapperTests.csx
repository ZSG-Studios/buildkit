using System.Text.Json.Nodes;

/// <summary>Typed references clear as slots. Scalar ids and unrelated records keep their own rules.</summary>
public static class BlueprintWrapperTests
{
	static JsonObject ObjectRef( Guid id ) => new JsonObject { ["_type"] = "gameobject", ["go"] = id.ToString() };

	static JsonObject BodyRef( Guid go, Guid body ) => new JsonObject
	{
		["_type"] = "component", ["go"] = go.ToString(), ["component_id"] = body.ToString(), ["component_type"] = "Rigidbody"
	};

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 6 );
		try
		{
			var inside = world.Prop( Vector3.Zero );
			var outside = world.Prop( new Vector3( 100, 0, 0 ) );
			var body = inside.GetComponent<Rigidbody>().Id;
			var other = outside.GetComponent<Rigidbody>().Id;
			var fresh = Guid.NewGuid();
			var freshBody = Guid.NewGuid();
			var unknown = Guid.NewGuid();
			var ids = new Dictionary<string, Guid> { [inside.Id.ToString()] = fresh, [body.ToString()] = freshBody };
			var scene = new BlueprintSceneIds( Game.ActiveScene );
			var local = BodyRef( inside.Id, body );
			BlueprintSanitizer.Rewrite( new JsonArray( local ), ids, scene );
			check.Equal( 0, scene.Walks, "internal references never need a scene walk" );
			check.Equal( fresh, local["go"].GetValue<Guid>(), "live internal owner follows paste" );
			check.Equal( freshBody, local["component_id"].GetValue<Guid>(), "live internal body follows paste" );

			var remote = outside.Id.ToString();
			var record = ObjectRef( outside.Id );
			record["Payload"] = "keep";
			var slots = new JsonArray( ObjectRef( outside.Id ), ObjectRef( inside.Id ), BodyRef( outside.Id, other ),
				BodyRef( inside.Id, other ), BodyRef( outside.Id, body ), ObjectRef( unknown ) );
			var data = new JsonObject
			{
				["Target"] = ObjectRef( outside.Id ),
				["Slots"] = slots,
				["Source"] = BodyRef( outside.Id, other ),
				["Scalar"] = remote,
				["IdValue"] = remote,
				["Model"] = new JsonObject { ["Id"] = remote, ["Path"] = "asset.vmdl" },
				["Record"] = record
			};
			BlueprintSanitizer.Rewrite( data, ids, scene );
			check.True( data.ContainsKey( "Target" ) && data["Target"] is null, "first deferred write keeps a null property" );
			check.True( data.ContainsKey( "Source" ) && data["Source"] is null, "later deferred write clears a component" );
			check.Equal( 6, slots.Count, "array indices preserved" );
			check.True( slots[0] is null && slots[2] is null, "external array references cleared" );
			check.True( slots[3] is null && slots[4] is null, "neither half of a mixed external reference can survive" );
			check.Equal( fresh, slots[1]["go"].GetValue<Guid>(), "internal sibling follows paste" );
			check.Equal( unknown.ToString(), slots[5]["go"].GetValue<string>(), "unknown object reference unchanged" );
			check.Equal( Guid.Empty, data["Scalar"].GetValue<Guid>(), "external scalar remains a typed empty id" );
			check.Equal( remote, data["IdValue"].GetValue<string>(), "prefab id intact" );
			check.Equal( remote, data["Model"]["Id"].GetValue<string>(), "resource id intact" );
			check.Equal( "keep", data["Record"]["Payload"].GetValue<string>(), "custom record preserved" );
			check.Equal( Guid.Empty, data["Record"]["go"].GetValue<Guid>(), "custom record still sanitized" );
			check.Equal( 1, scene.Walks, "one shared scene snapshot" );
		}
		finally
		{
			world.Clean();
		}
		return check.Result();
	}
}
