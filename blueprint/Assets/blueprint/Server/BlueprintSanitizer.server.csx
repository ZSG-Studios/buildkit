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
	/// <summary>
	/// Gives every object and component in <paramref name="objects"/> a new id and clears references to
	/// objects outside them that live in <paramref name="scene"/>. Changes <paramref name="objects"/> in place,
	/// so pass a copy.
	/// </summary>
	public static void Prepare( JsonArray objects, Scene scene )
	{
		if ( objects is null ) return;

		var ids = SceneUtility.MakeIdGuidsUnique( new JsonObject { ["Objects"] = objects } );
		var own = new HashSet<Guid>( ids.Values );
		var outside = new List<JsonValue>();

		Json.WalkJsonTree( objects, ( string key, JsonValue value ) =>
		{
			// IdValue addresses a prefab's own objects, never the live scene.
			if ( key != "IdValue" && value.TryGetValue<Guid>( out var id ) && id != Guid.Empty && !own.Contains( id ) && IsInScene( scene, id ) )
				outside.Add( value );

			return value;
		}, ( string key, JsonObject obj ) => obj );

		// Don't change the tree while the walk is reading it.
		foreach ( var value in outside )
			value.ReplaceWith( Guid.Empty );
	}

	static bool IsInScene( Scene scene, Guid id )
	{
		if ( !scene.IsValid() ) return false;

		return scene.Directory.FindByGuid( id )?.Scene == scene || scene.Directory.FindComponentByGuid( id )?.Scene == scene;
	}
}
