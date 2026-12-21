using System.Text.Json.Nodes;

public static class BlueprintParsedIdTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		const string mixed = "AbCDef09-1234-4567-89AB-CDef01234567";
		var key = mixed.ToLowerInvariant();
		var source = new JsonArray( mixed, Guid.Empty.ToString(), mixed.Replace( "-", "" ),
			"0xcdef09-1234-4567-89ab-cdef01234567", mixed + "1", mixed.Replace( "-", "_" ),
			"{" + mixed + "}", false, 42, null );
		var held = JsonNode.Parse( source.ToJsonString() ).AsArray();
		held.Add( JsonNode.Parse( "\"\\u0041bCDef09-1234-4567-89AB-CDef01234567\"" ) );
		var before = held.ToJsonString();
		var scene = new BlueprintSceneIds( Game.ActiveScene );
		var previous = Guid.Empty;
		for ( var pass = 0; pass < 2; pass++ )
		{
			var copy = held.DeepClone().AsArray();
			var fresh = Guid.NewGuid();
			BlueprintSanitizer.Rewrite( copy, new Dictionary<string, Guid> { [key] = fresh }, scene );
			check.True( fresh != previous && copy[0].GetValue<Guid>() == fresh && copy[10].GetValue<Guid>() == fresh,
				"parsed mixed-case and escaped ids follow the current paste" );
			for ( var i = 1; i < 10; i++ )
				check.True( held[i]?.ToJsonString() == copy[i]?.ToJsonString(), "excluded scalar unchanged " + i );
			check.Equal( before, held.ToJsonString(), "the source stays unchanged" );
			previous = fresh;
		}
		check.Equal( 0, scene.Walks, "no external lookup for internal ids or malformed scalars" );
		check.Equal( key, BlueprintSanitizer.ReadGuid( JsonValue.Create( mixed ) ), "in-memory string fallback" );
		check.Equal( previous.ToString(), BlueprintSanitizer.ReadGuid( JsonValue.Create( previous ) ), "typed id fallback" );
		return check.Result();
	}
}
