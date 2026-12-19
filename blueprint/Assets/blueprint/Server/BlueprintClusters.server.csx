//
// Host only. Splits a blueprint's roots into groups that can be read apart. The engine resolves a
// reference between objects (a weld's body, a link, a wire) only when both are read in one batch, so
// roots that refer to each other, directly or through others, form one group and are read together.
// Roots that share nothing are each their own group. Found with one walk over the blueprint's JSON,
// which also collects every id it holds. The walk is itself sliced: a paste walks a few roots per tick
// within the runner's read budget (Step), and the held blueprint keeps the finished result for its
// next pastes.
//

using System.Text.Json.Nodes;

/// <summary>
/// The groups of roots one paste reads together, and every object and component id the blueprint holds.
/// </summary>
public sealed class BlueprintClusters
{
	readonly List<List<string>> references = new();
	readonly Dictionary<string, int> owner = new();
	readonly HashSet<string> seen = new();
	readonly List<int> parent = new();

	/// <summary>
	/// The groups, each a list of root indices in blueprint order, ordered by their first root. Empty
	/// until <see cref="IsComplete"/>.
	/// </summary>
	public List<List<int>> Groups { get; set; } = new();

	/// <summary>
	/// Every object and component id the blueprint holds, in lower case, each once, in blueprint order
	/// (as <see cref="BlueprintSanitizer.CollectIds"/> finds them). Whole once <see cref="IsComplete"/>.
	/// </summary>
	public List<string> Ids { get; set; } = new();

	/// <summary>
	/// How many objects, children included, each root walked so far holds, by root index.
	/// </summary>
	public List<int> Sizes { get; set; } = new();

	/// <summary>
	/// How many roots have been walked.
	/// </summary>
	public int Walked => Sizes.Count;

	/// <summary>
	/// True once every root is walked and the groups are found.
	/// </summary>
	public bool IsComplete { get; private set; }

	/// <summary>
	/// The objects, children included, the largest group holds: the most one read of this blueprint costs.
	/// </summary>
	public int Largest => Groups.Count == 0 ? 0 : Groups.Max( x => x.Sum( i => Sizes[i] ) );

	/// <summary>
	/// The groups of <paramref name="roots"/>, found at once. Entries that aren't objects are left out
	/// of every group.
	/// </summary>
	public static BlueprintClusters Find( JsonArray roots )
	{
		var result = new BlueprintClusters();
		result.Step( roots, null );
		return result;
	}

	/// <summary>
	/// Walks the next roots of <paramref name="roots"/> while <paramref name="driver"/>'s read budget takes
	/// their objects (<see cref="BlueprintPasteDriver.TryReserve"/>; null walks them all), and finds the
	/// groups after the last. Returns <see cref="IsComplete"/>.
	/// </summary>
	public bool Step( JsonArray roots, BlueprintPasteDriver driver )
	{
		if ( IsComplete ) return true;

		var count = roots?.Count ?? 0;
		while ( Walked < count )
		{
			var i = Walked;
			var root = roots[i] as JsonObject;
			var size = root is null ? 0 : CountObjects( root );
			if ( driver is not null && size > 0 && !driver.TryReserve( size ) ) return false;

			Sizes.Add( size );
			parent.Add( i );
			var referenced = new List<string>();
			references.Add( referenced );
			if ( root is null ) continue;

			var defined = new List<string>();
			Walk( root, defined, referenced );
			foreach ( var id in defined )
			{
				if ( seen.Add( id ) ) Ids.Add( id );

				// An id two roots both claim joins them: reading them apart would give one of them the wrong id.
				if ( owner.TryGetValue( id, out var other ) ) Union( i, other );
				else owner[id] = i;
			}
		}

		Finish( roots, count );
		return true;
	}

	void Finish( JsonArray roots, int count )
	{
		for ( var i = 0; i < count; i++ )
		{
			foreach ( var id in references[i] )
			{
				if ( owner.TryGetValue( id, out var other ) && other != i ) Union( i, other );
			}
		}

		var groupOf = new Dictionary<int, List<int>>();
		for ( var i = 0; i < count; i++ )
		{
			if ( roots[i] is not JsonObject ) continue;

			var top = Top( i );
			if ( !groupOf.TryGetValue( top, out var group ) )
			{
				group = new List<int>();
				groupOf[top] = group;
				Groups.Add( group );
			}

			group.Add( i );
		}

		// Only the groups, ids and sizes are kept with the held blueprint.
		references.Clear();
		owner.Clear();
		seen.Clear();
		parent.Clear();
		IsComplete = true;
	}

	// The ids a root's objects and components hold as their own, and every other id-looking value in it.
	static void Walk( JsonNode node, List<string> defined, List<string> referenced )
	{
		if ( node is JsonArray array )
		{
			foreach ( var item in array ) Walk( item, defined, referenced );
			return;
		}

		if ( node is JsonValue )
		{
			if ( BlueprintSanitizer.ReadGuid( node ) is { } value ) referenced.Add( value );
			return;
		}

		if ( node is not JsonObject obj ) return;

		foreach ( var pair in obj )
		{
			if ( pair.Key == BlueprintSanitizer.IdKey && BlueprintSanitizer.ReadGuid( pair.Value ) is { } id ) defined.Add( id );
			else Walk( pair.Value, defined, referenced );
		}
	}

	// One root entry and every child under it.
	static int CountObjects( JsonObject obj )
	{
		var count = 1;
		if ( obj["Children"] is not JsonArray children ) return count;

		foreach ( var child in children )
		{
			if ( child is JsonObject childObject ) count += CountObjects( childObject );
		}

		return count;
	}

	int Top( int i )
	{
		while ( parent[i] != i )
		{
			parent[i] = parent[parent[i]];
			i = parent[i];
		}

		return i;
	}

	void Union( int a, int b )
	{
		var x = Top( a );
		var y = Top( b );
		if ( x == y ) return;

		// The smaller index leads, so groups keep blueprint order.
		if ( x < y ) parent[y] = x;
		else parent[x] = y;
	}
}
