//
// Host only. Builds one Duplicator copy out of several smaller ones, so a big copy can be serialized a
// slice of roots at a time. DuplicationData.CreateFromObjects serializes each root on its own (an id
// a root refers to is written as it is, whether or not that object is in the same call), so appending
// the slices in order gives the same objects as one call: their Objects concatenated, their bounds
// joined, their preview models appended and their packages each once (BlueprintCopyMergeTests).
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
}
