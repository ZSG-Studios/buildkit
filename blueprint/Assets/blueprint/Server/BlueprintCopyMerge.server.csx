//
// Host only. Builds one Duplicator copy out of several smaller ones, so a big copy is serialized a
// slice of roots at a time in the Copy lane (BlueprintCopyJob). DuplicationData.CreateFromObjects
// serializes each root on its own (an id a root refers to is written as it is, whether or not that
// object is in the same call), so appending the slices in order gives the same objects as one call:
// their Objects concatenated, their bounds joined, their preview models appended and their packages
// each once (BlueprintCopyMergeTests). WriteNode and WriteText put the merged slices together as the
// blueprint tree and its text, from the per-slice texts the job recorded, so no step ever serializes
// the whole copy at once.
//

using System.Text.Json.Nodes;

/// <summary>
/// One Duplicator copy merged from slices made by <see cref="DuplicationData.CreateFromObjects"/>
/// around the same origin.
/// </summary>
public sealed class BlueprintCopyMerge
{
	readonly HashSet<string> packages = new();
	bool bounded;

	/// <summary>
	/// The merged copy so far.
	/// </summary>
	public DuplicationData Data { get; private set; } = new()
	{
		Objects = new JsonArray(),
		Bounds = BBox.FromPositionAndSize( 0, 0.01f ),
		PreviewModels = new(),
		Packages = new()
	};

	/// <summary>
	/// How many non-empty slices were appended.
	/// </summary>
	public int Slices { get; private set; }

	/// <summary>
	/// Moves <paramref name="slice"/>'s objects (in order), preview models, bounds and packages into
	/// <see cref="Data"/>. The slice's object list is left empty. An empty slice changes nothing.
	/// </summary>
	public void Append( DuplicationData slice )
	{
		if ( slice?.Objects is null || slice.Objects.Count == 0 ) return;

		// A JSON node belongs to one parent: take each out of the slice before adding it here.
		var nodes = new List<JsonNode>( slice.Objects.Count );
		foreach ( var node in slice.Objects ) nodes.Add( node );
		slice.Objects.Clear();
		foreach ( var node in nodes ) Data.Objects.Add( node );

		if ( slice.PreviewModels is not null ) Data.PreviewModels.AddRange( slice.PreviewModels );

		Data.Bounds = bounded ? Data.Bounds.AddBBox( slice.Bounds ) : slice.Bounds;
		bounded = true;

		if ( slice.Packages is not null )
		{
			foreach ( var package in slice.Packages )
			{
				if ( package is not null && packages.Add( package ) ) Data.Packages.Add( package );
			}
		}

		Slices++;
	}

	/// <summary>
	/// The merged copy as blueprint text, remembering <paramref name="origin"/>: the per-slice texts the
	/// copy job recorded as it went (each slice's own JSON, so no step ever writes the whole blueprint
	/// at once), joined under one root object. <see cref="BlueprintData.Read"/> takes it like a copy
	/// written whole (BlueprintCopySliceTests).
	/// </summary>
	public string WriteText( List<string> sliceTexts, Transform origin )
	{
		var text = new System.Text.StringBuilder( 4096 );
		text.Append( "{\"Objects\":" );
		if ( sliceTexts is null || sliceTexts.Count == 0 ) text.Append( "[]" );
		else
		{
			text.Append( '[' );
			for ( var i = 0; i < sliceTexts.Count; i++ )
			{
				if ( i > 0 ) text.Append( ',' );

				// Each slice's text is its own "[...]" array; its objects join the one Objects array.
				text.Append( sliceTexts[i], 1, sliceTexts[i].Length - 2 );
			}

			text.Append( ']' );
		}

		text.Append( ",\"Bounds\":" ).Append( Json.ToNode( Data.Bounds ).ToJsonString() );
		text.Append( ",\"PreviewModels\":" ).Append( Json.ToNode( Data.PreviewModels ).ToJsonString() );
		text.Append( ",\"Packages\":" ).Append( StringsText( Data.Packages ) );
		text.Append( ",\"" ).Append( BlueprintData.OriginKey ).Append( "\":" ).Append( Json.ToNode( origin ).ToJsonString() );
		text.Append( '}' );
		return text.ToString();
	}

	/// <summary>
	/// The merged copy as a blueprint tree, remembering <paramref name="origin"/>: the objects move out
	/// of <see cref="Data"/> into the tree, so call it once, at the end. Its text is what
	/// <see cref="WriteText"/> wrote, so <see cref="BlueprintData.From"/> takes the two together without
	/// parsing the text again.
	/// </summary>
	public JsonObject WriteNode( Transform origin )
	{
		var root = new JsonObject();
		root["Objects"] = Data.Objects;
		root["Bounds"] = Json.ToNode( Data.Bounds );
		root["PreviewModels"] = Json.ToNode( Data.PreviewModels );
		root["Packages"] = StringsNode( Data.Packages );
		root[BlueprintData.OriginKey] = Json.ToNode( origin );
		return root;
	}

	static JsonNode StringsNode( List<string> items )
	{
		var array = new JsonArray();
		if ( items is not null )
		{
			foreach ( var item in items ) array.Add( JsonValue.Create( item ) );
		}

		return array;
	}

	static string StringsText( List<string> items ) => StringsNode( items ).ToJsonString();
}
