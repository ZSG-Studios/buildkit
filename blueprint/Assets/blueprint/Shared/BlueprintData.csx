using System.Text.Json.Nodes;

/// <summary>
/// A blueprint as saved, sent and pasted: the Duplicator's own <see cref="DuplicationData"/> JSON, plus
/// where it was copied from (<see cref="OriginKey"/>) so it can go back to the same place. Sandbox's
/// Duplicator ignores the extra field, so a blueprint file is also a valid dupe, and a dupe a blueprint.
/// </summary>
public sealed class BlueprintData
{
	/// <summary>
	/// The JSON field holding the world transform the blueprint was copied around.
	/// </summary>
	public const string OriginKey = "BlueprintOrigin";

	/// <summary>
	/// The serialized root objects, in selection space (see <see cref="DuplicationData"/>).
	/// </summary>
	public JsonArray Objects { get; private set; }

	/// <summary>
	/// The bounds of every object, in selection space.
	/// </summary>
	public BBox Bounds { get; private set; }

	/// <summary>
	/// Where the selection space sat in the world when it was copied, or null for a plain dupe.
	/// </summary>
	public Transform? Origin { get; private set; }

	/// <summary>
	/// Cloud packages the objects use.
	/// </summary>
	public List<string> Packages { get; private set; }

	/// <summary>
	/// The JSON this was read from.
	/// </summary>
	public string Text { get; private set; }

	/// <summary>
	/// How many root objects the blueprint holds.
	/// </summary>
	public int Count => Objects?.Count ?? 0;

	int totalObjects = -1;

	/// <summary>
	/// How many objects the blueprint holds in all: every root and every child under it.
	/// </summary>
	public int TotalObjects
	{
		get
		{
			if ( totalObjects < 0 ) totalObjects = CountObjects( Objects );
			return totalObjects;
		}
	}

	// Each entry of an object array is an object; its "Children" array holds more.
	static int CountObjects( JsonArray objects )
	{
		if ( objects is null ) return 0;

		var count = 0;
		foreach ( var entry in objects )
		{
			if ( entry is not JsonObject obj ) continue;

			count++;
			if ( obj["Children"] is JsonArray children ) count += CountObjects( children );
		}

		return count;
	}

	/// <summary>
	/// Writes a Duplicator copy as blueprint JSON, remembering <paramref name="origin"/>.
	/// </summary>
	public static string Write( DuplicationData dupe, Transform origin ) => WriteNode( dupe, origin ).ToJsonString();

	/// <summary>
	/// Writes a Duplicator copy as a blueprint JSON tree, remembering <paramref name="origin"/>. Its text
	/// is <c>ToJsonString()</c>; <see cref="From"/> makes it a blueprint without parsing that text again.
	/// </summary>
	public static JsonObject WriteNode( DuplicationData dupe, Transform origin )
	{
		var root = JsonNode.Parse( Json.Serialize( dupe ) ).AsObject();
		root[OriginKey] = Json.ToNode( origin );
		return root;
	}

	/// <summary>
	/// Reads blueprint or dupe JSON, or returns null when it isn't one or its bounds or origin aren't
	/// real numbers.
	/// </summary>
	public static BlueprintData Read( string text )
	{
		if ( string.IsNullOrWhiteSpace( text ) ) return null;

		try
		{
			return JsonNode.Parse( text ) is JsonObject root ? From( root, text ) : null;
		}
		catch ( Exception )
		{
			return null;
		}
	}

	/// <summary>
	/// The blueprint in <paramref name="root"/>, a parsed or freshly written blueprint tree whose text is
	/// <paramref name="text"/>, or null when it isn't one or its bounds or origin aren't real numbers.
	/// The blueprint keeps the tree: don't change it afterwards.
	/// </summary>
	public static BlueprintData From( JsonObject root, string text )
	{
		if ( root is null ) return null;

		try
		{
			if ( root["Objects"] is not JsonArray objects ) return null;

			DropRemoved( objects );
			var data = new BlueprintData { Objects = objects, Text = text };
			if ( root["Bounds"] is { } bounds ) data.Bounds = Json.FromNode<BBox>( bounds );
			if ( root[OriginKey] is { } origin ) data.Origin = Json.FromNode<Transform>( origin );
			// A forged NaN or infinite bounds or origin would place the paste nowhere real.
			if ( !BlueprintPlacement.IsFinite( data.Bounds ) ) return null;
			if ( data.Origin is { } at && !BlueprintPlacement.IsFinite( at ) ) return null;
			data.Packages = root["Packages"] is { } packages ? Json.FromNode<List<string>>( packages ) : new List<string>();
			data.Packages ??= new List<string>();
			return data;
		}
		catch ( Exception )
		{
			return null;
		}
	}

	// Circuit parts that only ran in the Sandbox Extender and are gone. A save holding one still pastes:
	// its prop stays, without the part and the wires from it.
	static readonly HashSet<string> removedParts = new() { "CircuitMicrophone", "CircuitVoiceCommandGate", "CircuitVoiceSpeaker" };

	// Takes the removed parts out of a parsed tree. The saved text keeps them.
	static void DropRemoved( JsonArray objects )
	{
		var ids = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		DropParts( objects, ids );
		if ( ids.Count > 0 ) DropWires( objects, ids );
	}

	static void DropParts( JsonArray objects, HashSet<string> ids )
	{
		foreach ( var entry in objects )
		{
			if ( entry is not JsonObject obj ) continue;
			if ( obj["Children"] is JsonArray children ) DropParts( children, ids );
			if ( obj["Components"] is not JsonArray components ) continue;

			var dropped = false;
			for ( var i = components.Count - 1; i >= 0; i-- )
			{
				if ( components[i] is not JsonObject part || part["__type"]?.ToString() is not { } type ||
					!removedParts.Contains( type ) ) continue;
				if ( part["__guid"]?.ToString() is { } id ) ids.Add( id );
				components.RemoveAt( i );
				dropped = true;
			}
			// A cable view only belongs beside another Circuit part; alone it would refuse the paste.
			if ( !dropped || components.Any( x => x is JsonObject part && part["CircuitFormat"] is not null ) ) continue;
			for ( var i = components.Count - 1; i >= 0; i-- )
				if ( components[i] is JsonObject view && view["__type"]?.ToString() == "CircuitCableView" ) components.RemoveAt( i );
		}
	}

	static void DropWires( JsonArray objects, HashSet<string> ids )
	{
		foreach ( var entry in objects )
		{
			if ( entry is not JsonObject obj ) continue;
			if ( obj["Children"] is JsonArray children ) DropWires( children, ids );
			if ( obj["Components"] is not JsonArray components ) continue;

			foreach ( var item in components )
			{
				if ( item is not JsonObject component ) continue;
				foreach ( var key in new[] { "Wires", "Paths" } )
				{
					if ( component[key] is not JsonArray wires ) continue;
					for ( var i = wires.Count - 1; i >= 0; i-- )
						if ( wires[i] is JsonObject wire && wire["Source"] is JsonObject source &&
							source["component_id"]?.ToString() is { } id && ids.Contains( id ) ) wires.RemoveAt( i );
				}
			}
		}
	}

	/// <summary>
	/// This blueprint as Duplicator data without preview models: what limits and spawn events read.
	/// </summary>
	public DuplicationData ToDuplication() => new()
	{
		Objects = Objects,
		Bounds = Bounds,
		Packages = Packages,
		PreviewModels = new()
	};
}
