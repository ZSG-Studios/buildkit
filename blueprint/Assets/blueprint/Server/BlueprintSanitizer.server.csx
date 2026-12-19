//
// Host only. Readies a blueprint's JSON for one paste, the way Sandbox's Duplicator does (its own
// version is internal): every object gets fresh ids, references between the pasted objects follow
// them, and references to anything else in the scene are cleared.
//

using System.Text.Json.Nodes;

/// <summary>
/// Paste-time JSON preparation.
/// </summary>
public static class BlueprintSanitizer
{
	const string IdKey = "__guid";
	const string Empty = "00000000-0000-0000-0000-000000000000";

	/// <summary>
	/// Gives every object and component in <paramref name="objects"/> a new id and clears references to
	/// objects outside them that live in <paramref name="scene"/>. Changes <paramref name="objects"/> in place,
	/// so pass a copy.
	/// </summary>
	public static void Prepare( JsonArray objects, Scene scene )
	{
		if ( objects is null ) return;

		var ids = new Dictionary<string, Guid>();
		CollectIds( objects, ids );
		Rewrite( objects, ids, SceneIds( scene ) );
	}

	// Every object and component id in the tree, each mapped to a fresh one.
	static void CollectIds( JsonNode node, Dictionary<string, Guid> ids )
	{
		if ( node is JsonArray array )
		{
			foreach ( var item in array ) CollectIds( item, ids );
			return;
		}

		if ( node is not JsonObject obj ) return;

		foreach ( var pair in obj )
		{
			if ( pair.Key == IdKey && ReadGuid( pair.Value ) is { } id )
				ids[id] = Guid.NewGuid();
			else
				CollectIds( pair.Value, ids );
		}
	}

	static void Rewrite( JsonNode node, Dictionary<string, Guid> ids, HashSet<string> scene )
	{
		if ( node is JsonArray array )
		{
			for ( var i = 0; i < array.Count; i++ )
			{
				var replaced = Replacement( null, array[i], ids, scene );
				if ( replaced is not null ) array[i] = replaced;
				else Rewrite( array[i], ids, scene );
			}

			return;
		}

		if ( node is not JsonObject obj ) return;

		// Read the keys first: the object can't change while it's being enumerated.
		foreach ( var key in obj.Select( x => x.Key ).ToList() )
		{
			var replaced = Replacement( key, obj[key], ids, scene );
			if ( replaced is not null ) obj[key] = replaced;
			else Rewrite( obj[key], ids, scene );
		}
	}

	// The new value for one id-looking string, or null to leave it. New values hold a Guid, not a string:
	// the engine reads ids with GetValue<Guid>, which a string value made in memory refuses.
	static JsonNode Replacement( string key, JsonNode value, Dictionary<string, Guid> ids, HashSet<string> scene )
	{
		if ( ReadGuid( value ) is not { } id ) return null;

		if ( ids.TryGetValue( id, out var fresh ) ) return JsonValue.Create( fresh );

		// IdValue addresses a prefab's own objects, never the live scene.
		if ( key != "IdValue" && scene.Contains( id ) ) return JsonValue.Create( Guid.Empty );

		return null;
	}

	// A non-empty id written as a JSON string, in lower case, or null. Reads the JSON text rather than
	// the value: a tree made in memory holds Guid values, a parsed one holds strings.
	static string ReadGuid( JsonNode node )
	{
		if ( node is not JsonValue ) return null;

		var json = node.ToJsonString();
		if ( json.Length != 38 || json[0] != '"' || json[37] != '"' ) return null;

		var text = json.Substring( 1, 36 ).ToLowerInvariant();
		return LooksLikeGuid( text ) && text != Empty ? text : null;
	}

	// The 8-4-4-4-12 hex form JSON ids are written in.
	static bool LooksLikeGuid( string text )
	{
		if ( text is null || text.Length != 36 ) return false;

		for ( var i = 0; i < 36; i++ )
		{
			var c = text[i];
			var dash = i == 8 || i == 13 || i == 18 || i == 23;
			if ( dash ? c != '-' : !IsHex( c ) ) return false;
		}

		return true;
	}

	static bool IsHex( char c ) => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

	// Every object and component id in the live scene.
	static HashSet<string> SceneIds( Scene scene )
	{
		var ids = new HashSet<string>();
		if ( !scene.IsValid() ) return ids;

		foreach ( var go in scene.GetAllObjects( false ) )
		{
			ids.Add( go.Id.ToString() );
			foreach ( var component in go.Components.GetAll() )
				ids.Add( component.Id.ToString() );
		}

		return ids;
	}
}
