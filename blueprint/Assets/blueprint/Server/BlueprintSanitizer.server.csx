//
// Host only. Readies a blueprint's JSON for one paste, the way Sandbox's Duplicator does (its own
// version is internal): every object gets fresh ids, references between the pasted objects follow
// them, and references to anything else in the scene are cleared. The ids a blueprint holds are
// collected once per held blueprint; each paste maps them to fresh ones and rewrites one root at a
// time. References to the rest of the scene are checked against a snapshot of its ids, shared across
// ticks and taken again at most once per tick, only when a paste holds an id from outside itself that
// an older snapshot doesn't know (BlueprintSceneIds).
//

using System.Text.Json.Nodes;

/// <summary>
/// Paste-time JSON preparation.
/// </summary>
public static class BlueprintSanitizer
{
	/// <summary>
	/// The JSON key an object or component keeps its own id under.
	/// </summary>
	public const string IdKey = "__guid";
	const string Empty = "00000000-0000-0000-0000-000000000000";

	/// <summary>
	/// Gives every object and component in <paramref name="objects"/> a new id and clears references to
	/// objects outside them that live in <paramref name="scene"/>. Changes <paramref name="objects"/> in place,
	/// so pass a copy.
	/// </summary>
	public static void Prepare( JsonArray objects, Scene scene )
	{
		if ( objects is null ) return;

		Rewrite( objects, FreshIds( CollectIds( objects ) ), new BlueprintSceneIds( scene ) );
	}

	/// <summary>
	/// Every object and component id in <paramref name="node"/>'s tree, in lower case, each once.
	/// </summary>
	public static List<string> CollectIds( JsonNode node )
	{
		var seen = new HashSet<string>();
		var ids = new List<string>();
		Collect( node, seen, ids );
		return ids;
	}

	/// <summary>
	/// A fresh id for each of <paramref name="ids"/>: one paste's id map.
	/// </summary>
	public static Dictionary<string, Guid> FreshIds( List<string> ids )
	{
		var map = new Dictionary<string, Guid>( ids?.Count ?? 0 );
		if ( ids is null ) return map;

		foreach ( var id in ids ) map[id] = Guid.NewGuid();
		return map;
	}

	/// <summary>
	/// A prefab instance keeps the ids of its objects and components here, from the prefab's to its own:
	/// each value is an id the paste holds, and needs a fresh one.
	/// </summary>
	public const string PrefabIdsKey = "__PrefabIdToInstanceId";

	static void Collect( JsonNode node, HashSet<string> seen, List<string> ids )
	{
		if ( node is JsonArray array )
		{
			foreach ( var item in array ) Collect( item, seen, ids );
			return;
		}

		if ( node is not JsonObject obj ) return;

		foreach ( var pair in obj )
		{
			if ( pair.Key == IdKey && ReadGuid( pair.Value ) is { } id )
			{
				if ( seen.Add( id ) ) ids.Add( id );
			}
			else if ( pair.Key == PrefabIdsKey && pair.Value is JsonObject lookup )
			{
				foreach ( var entry in lookup )
				{
					if ( ReadGuid( entry.Value ) is { } instance && seen.Add( instance ) ) ids.Add( instance );
				}
			}
			else
			{
				Collect( pair.Value, seen, ids );
			}
		}
	}

	/// <summary>
	/// Rewrites the ids in <paramref name="node"/> in place: ids in <paramref name="ids"/> become their
	/// fresh ones, and ids of other objects or components in <paramref name="scene"/> are cleared.
	/// </summary>
	public static void Rewrite( JsonNode node, Dictionary<string, Guid> ids, BlueprintSceneIds scene )
	{
		if ( node is JsonArray array )
		{
			for ( var i = 0; i < array.Count; i++ )
			{
				var item = array[i];
				if ( item is JsonValue )
				{
					var replaced = Replacement( null, item, ids, scene );
					if ( replaced is not null ) array[i] = replaced;
				}
				else if ( item is JsonObject && ExternalReference( item, ids, scene ) ) array[i] = null;
				else if ( item is not null ) Rewrite( item, ids, scene );
			}

			return;
		}

		if ( node is not JsonObject obj ) return;

		// A resource reference (a model, a material) is {Id, Path}: its Id names a resource, not an object.
		var resource = obj.ContainsKey( "Path" );

		// Recurse into children now, but defer writes to this object until enumeration ends.
		// A component with only its own id needs no list.
		string firstKey = null;
		JsonNode firstValue = null;
		List<KeyValuePair<string, JsonNode>> more = null;
		foreach ( var pair in obj )
		{
			var item = pair.Value;
			if ( item is null ) continue;
			JsonNode replaced = null;
			if ( item is JsonValue )
			{
				if ( resource && pair.Key == "Id" ) continue;
				// A device label can literally contain a UUID. It is text, never a link.
				if ( pair.Key == "WireLabel" && BlueprintCircuitFormat.IsPart( obj["__type"]?.ToString() ) ) continue;
				replaced = Replacement( pair.Key, item, ids, scene );
				if ( replaced is null ) continue;
			}
			else if ( item is not JsonObject || !ExternalReference( item, ids, scene ) )
			{
				Rewrite( item, ids, scene );
				continue;
			}

			// Typed external wrappers still queue a real null write.
			if ( firstKey is null )
			{
				firstKey = pair.Key;
				firstValue = replaced;
			}
			else
			{
				more ??= new List<KeyValuePair<string, JsonNode>>();
				more.Add( new KeyValuePair<string, JsonNode>( pair.Key, replaced ) );
			}
		}

		if ( firstKey is not null ) obj[firstKey] = firstValue;
		if ( more is null ) return;
		foreach ( var change in more ) obj[change.Key] = change.Value;
	}

	// Only the engine's reference wrappers may be replaced as a whole. Other objects
	// (including resources, prefab metadata and custom records) retain their normal walk.
	static bool ExternalReference( JsonNode value, Dictionary<string, Guid> ids, BlueprintSceneIds scene )
	{
		if ( value is not JsonObject obj || obj.Count < 2 || obj.Count > 4 ) return false;
		if ( obj["_type"] is not JsonValue type || !type.TryGetValue<string>( out var kind ) ) return false;
		if ( kind == "gameobject" && obj.Count == 2 )
			return ReadGuid( obj["go"] ) is { } target && !ids.ContainsKey( target ) && scene.Contains( target );

		if ( kind != "component" || obj.Count < 3 ) return false;
		if ( obj.Count == 4 && (obj["component_type"] is not JsonValue name || !name.TryGetValue<string>( out _ )) ) return false;
		if ( ReadGuid( obj["component_id"] ) is not { } component || ReadGuid( obj["go"] ) is not { } owner ) return false;
		return (!ids.ContainsKey( component ) && scene.Contains( component )) ||
			(!ids.ContainsKey( owner ) && scene.Contains( owner ));
	}

	// The new value for one id-looking string, or null to leave it. New values hold a Guid, not a string:
	// the engine reads ids with GetValue<Guid>, which a string value made in memory refuses.
	static JsonNode Replacement( string key, JsonNode value, Dictionary<string, Guid> ids, BlueprintSceneIds scene )
	{
		if ( ReadGuid( value ) is not { } id ) return null;

		if ( ids.TryGetValue( id, out var fresh ) ) return JsonValue.Create( fresh );

		// IdValue addresses a prefab's own objects, never the live scene.
		if ( key != "IdValue" && scene.Contains( id ) ) return JsonValue.Create( Guid.Empty );

		return null;
	}

	/// <summary>
	/// A non-empty id written as a JSON string, in lower case, or null. Anything but a string is passed
	/// over without allocating; a parsed id is read directly, and only a value made in memory (a tree
	/// made in memory holds Guid values, a parsed one holds strings) is read through its JSON text.
	/// </summary>
	public static string ReadGuid( JsonNode node )
	{
		if ( node is not JsonValue value ) return null;
		// Parsed clips keep JsonElement scalars after DeepClone. Check the canonical dashed
		// form directly in the JSON reader, decoding a string key only for a real id.
		if ( value.TryGetValue<System.Text.Json.JsonElement>( out var element ) )
		{
			if ( element.ValueKind != System.Text.Json.JsonValueKind.String ||
				!element.TryGetGuid( out var parsed ) || parsed == Guid.Empty ) return null;
			return parsed.ToString();
		}

		if ( value.GetValueKind() != System.Text.Json.JsonValueKind.String ) return null;

		string text;
		if ( value.TryGetValue<string>( out var raw ) )
		{
			if ( raw is null || raw.Length != 36 ) return null;
			text = raw.ToLowerInvariant();
		}
		else
		{
			var json = node.ToJsonString();
			if ( json.Length != 38 || json[0] != '"' || json[37] != '"' ) return null;
			text = json.Substring( 1, 36 ).ToLowerInvariant();
		}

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
			if ( dash )
			{
				if ( c != '-' ) return false;
			}
			else if ( !(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f') && !(c >= 'A' && c <= 'F') ) return false;
		}

		return true;
	}
}
