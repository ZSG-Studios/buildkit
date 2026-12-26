//
// Host only. Splits a blueprint's roots into strongly connected components that can be read apart.
// The engine resolves a reference to an object read in an EARLIER batch or in the same one
// (BlueprintSplitReadTests), so the components are read in reference order - a component another one
// refers to comes first - and packed into slices of at most ReadSliceObjects objects
// (BlueprintPasteJob). Roots that refer to each other in a cycle (a link pair, a wire loop) form one
// component; a paste reads it in slices like the rest and puts the references around the cycle back
// once every root is in. A single root is read in one piece, so one holding more than the policy's
// MaxGroupObjects is refused with group_too_big during the walk, without walking the rest of its tree.
// Found with one walk over the blueprint's JSON, which also
// collects every id it holds. The walk is itself sliced: a paste walks a few roots per tick within the
// runner's read budget, a copy job a batch per step, and the held blueprint keeps the finished result
// for its next pastes.
//

using System.Text.Json.Nodes;

/// <summary>
/// The components of roots one paste reads, in read order, and every object and component id the
/// blueprint holds.
/// </summary>
public sealed class BlueprintClusters
{
	// A completed graph belongs to one immutable BlueprintData.Objects array. A cache
	// created before the format check was installed cannot vouch for any of its roots.
	JsonArray checkedRoots;
	// Internal walk revision, independent of the on-disk Circuit format.
	const int WalkRevision = 6;
	int checkedVersion;
	int itemRevision;
	int refusedCap;
	readonly HashSet<string> required = new();
	public bool UnsupportedCircuit { get; private set; }
	public bool HasCircuit { get; private set; }

	public bool Matches( JsonArray roots )
	{
		if ( checkedRoots != roots || checkedVersion != WalkRevision ) return false;
		// A refusal under a temporary exclusion must not poison the restored clip.
		if ( UnsupportedCircuit && itemRevision != BlueprintGameItems.Revision() ) return false;
		if ( !TooBig ) return true;
		// This walk stopped counting at the first oversized root. A relaxed cap needs
		// a fresh walk, including format checks on the roots it never reached.
		var cap = BlueprintPolicy.Current().MaxGroupObjects;
		return cap > 0 && cap <= refusedCap;
	}

	// Cache the distinct, schema-approved names only. An addon may have been
	// unloaded since a previous paste. Never create an object to test registration.
	public bool Available()
	{
		if ( !HasCircuit ) return true;
		foreach ( var name in required )
			if ( Game.TypeLibrary.GetType<Component>( name ) is null ) return false;
		return true;
	}

	readonly List<List<string>> references = new();
	readonly Dictionary<string, int> owner = new();
	readonly HashSet<string> seen = new();
	readonly List<HashSet<int>> linked = new();

	/// <summary>
	/// The strongly connected components, in read order: a component another one refers to comes before
	/// the ones referring to it, and each one's roots are in blueprint order. Empty until
	/// <see cref="IsComplete"/>.
	/// </summary>
	public List<List<int>> Groups { get; set; } = new();

	/// <summary>
	/// Every object and component id the blueprint holds, in lower case, each once, in blueprint order
	/// (as <see cref="BlueprintSanitizer.CollectIds"/> finds them). Whole once <see cref="IsComplete"/>,
	/// unless <see cref="TooBig"/> stopped the walk early.
	/// </summary>
	public List<string> Ids { get; set; } = new();

	/// <summary>
	/// How many objects, children included, each root walked so far holds, by root index. A root alone
	/// past <see cref="GroupCap"/> is counted only up to the cap plus one.
	/// </summary>
	public List<int> Sizes { get; set; } = new();

	/// <summary>
	/// How many roots have been walked.
	/// </summary>
	public int Walked => Sizes.Count;

	/// <summary>
	/// True once every root is walked and the components are found, or the walk stopped on
	/// <see cref="TooBig"/>.
	/// </summary>
	public bool IsComplete { get; private set; }

	/// <summary>
	/// The objects, children included, the largest component holds: the most one read of this blueprint
	/// costs. Only meaningful once <see cref="IsComplete"/> and not <see cref="TooBig"/>.
	/// </summary>
	public int Largest => largest > 0 || Groups.Count == 0 ? largest : Groups.Max( x => x.Sum( i => Sizes[i] ) );

	// A completed graph retained across reload may predate this field. In that case
	// the getter above still computes the original bound rather than trusting zero.
	int largest;

	/// <summary>
	/// True when a root alone (with every child under it) held more than <see cref="GroupCap"/> objects:
	/// the blueprint is refused whatever the rest of it holds, and the rest was not walked.
	/// </summary>
	public bool TooBig { get; private set; }

	/// <summary>
	/// The refusal backstop while walking: a root alone bigger than this marks <see cref="TooBig"/>
	/// without walking its whole tree. 0 or less counts every root in full. Set from the policy before
	/// walking.
	/// </summary>
	public int GroupCap { get; set; }

	/// <summary>
	/// The components of <paramref name="roots"/>, found at once. Entries that aren't objects are left
	/// out of every component.
	/// </summary>
	public static BlueprintClusters Find( JsonArray roots )
	{
		var result = new BlueprintClusters();
		result.Step( roots, null );
		return result;
	}

	/// <summary>
	/// Walks the next roots of <paramref name="roots"/> while <paramref name="driver"/>'s read budget
	/// takes their objects (<see cref="BlueprintPasteDriver.TryReserve"/>; null walks them all), at most
	/// <paramref name="maxRoots"/> of them this call (0 for no limit), and finds the components after
	/// the last. Returns <see cref="IsComplete"/>.
	/// </summary>
	public bool Step( JsonArray roots, BlueprintPasteDriver driver, int maxRoots = 0 )
	{
		if ( IsComplete ) return true;
		if ( Walked == 0 )
		{
			checkedRoots = roots;
			checkedVersion = WalkRevision;
			itemRevision = BlueprintGameItems.Revision();
		}

		var count = roots?.Count ?? 0;
		var left = maxRoots <= 0 ? int.MaxValue : maxRoots;
		while ( Walked < count && left > 0 )
		{
			var i = Walked;
			var root = roots[i] as JsonObject;

			// A root alone past the cap can never be read within one item: refuse now, without walking
			// the rest of its tree (a root with thousands of children is found in the first few).
			var size = root is null ? 0 : CountObjects( root, GroupCap );
			if ( GroupCap > 0 && size > GroupCap )
			{
				refusedCap = GroupCap;
				TooBig = true;
				IsComplete = true;
				return true;
			}

			if ( driver is not null && size > 0 && !driver.TryReserve( size ) ) return false;

			Sizes.Add( size );
			linked.Add( new HashSet<int>() );
			var referenced = new List<string>();
			references.Add( referenced );
			left--;
			if ( root is null ) continue;

			var status = BlueprintCircuitFormat.Check( root, required );
			if ( status < 0 )
			{
				UnsupportedCircuit = true;
				IsComplete = true;
				return true;
			}
			if ( status > 0 ) HasCircuit = true;

			var defined = new List<string>();
			Walk( root, defined, referenced );
			foreach ( var id in defined )
			{
				if ( seen.Add( id ) ) Ids.Add( id );

				// An id two roots both claim joins them: reading them apart would give one of them the wrong id.
				if ( owner.TryGetValue( id, out var other ) )
				{
					linked[i].Add( other );
					linked[other].Add( i );
				}
				else owner[id] = i;
			}
		}

		if ( Walked >= count )
		{
			Finish( roots, count );
			return true;
		}

		return false;
	}

	void Finish( JsonArray roots, int count )
	{
		// The edges between roots: each one references the root that defines the id (the id claims made
		// one above are already there, both ways).
		for ( var i = 0; i < count; i++ )
		{
			foreach ( var id in references[i] )
			{
				if ( owner.TryGetValue( id, out var other ) && other != i ) linked[i].Add( other );
			}
		}

		var edges = new List<int[]>( count );
		for ( var i = 0; i < count; i++ ) edges.Add( linked[i].ToArray() );

		// Strongly connected components, iterative Tarjan: explicit stacks, no recursion, no generics.
		// Components come out in read order - everything a component can reach is completed, and so
		// emitted, before the component referring to it.
		var index = new int[count];
		var low = new int[count];
		var onStack = new bool[count];
		for ( var i = 0; i < count; i++ ) index[i] = -1;

		var stack = new List<int>();
		var callNode = new List<int>();
		var callEdge = new List<int>();
		var next = 0;

		for ( var start = 0; start < count; start++ )
		{
			if ( index[start] >= 0 || roots[start] is not JsonObject ) continue;

			index[start] = low[start] = next++;
			stack.Add( start );
			onStack[start] = true;
			callNode.Add( start );
			callEdge.Add( 0 );

			while ( callNode.Count > 0 )
			{
				var v = callNode[callNode.Count - 1];
				var node = edges[v];
				var at = callEdge[callNode.Count - 1];
				if ( at < node.Length )
				{
					callEdge[callNode.Count - 1] = at + 1;
					var w = node[at];
					if ( index[w] < 0 )
					{
						index[w] = low[w] = next++;
						stack.Add( w );
						onStack[w] = true;
						callNode.Add( w );
						callEdge.Add( 0 );
					}
					else if ( onStack[w] && index[w] < low[v] ) low[v] = index[w];
				}
				else
				{
					if ( low[v] == index[v] )
					{
						var group = new List<int>();
						// The completed graph is shared across turns and pastes. Record its
						// actual size here, not a decision about the current policy cap.
						var objects = 0;
						int w;
						do
						{
							w = stack[stack.Count - 1];
							stack.RemoveAt( stack.Count - 1 );
							onStack[w] = false;
							group.Add( w );
							objects += Sizes[w];
						}
						while ( w != v );

						group.Sort();
						Groups.Add( group );
						largest = Math.Max( largest, objects );
					}

					// The two call stacks are parallel: drop one frame from both, by the same index.
					var top = callNode.Count - 1;
					callNode.RemoveAt( top );
					callEdge.RemoveAt( top );
					if ( callNode.Count > 0 )
					{
						var parent = callNode[callNode.Count - 1];
						if ( low[v] < low[parent] ) low[parent] = low[v];
					}
				}
			}
		}

		// Only the components, ids and sizes are kept with the held blueprint.
		// Who holds each id is kept: a group bigger than a slice is read root by root.
		references.Clear();
		seen.Clear();
		linked.Clear();
		IsComplete = true;
	}

	/// <summary>The root that holds <paramref name="id"/> as its own, or -1.</summary>
	public int RootOf( string id ) => owner.TryGetValue( id, out var root ) ? root : -1;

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
			else if ( pair.Key == BlueprintSanitizer.PrefabIdsKey && pair.Value is JsonObject lookup )
			{
				foreach ( var entry in lookup )
				{
					if ( BlueprintSanitizer.ReadGuid( entry.Value ) is { } instance ) defined.Add( instance );
				}
			}
			else Walk( pair.Value, defined, referenced );
		}
	}

	// One root entry and every child under it, counted at most to cap + 1: a root alone past the cap is
	// refused, so the rest of its tree is never walked. 0 or less counts in full.
	static int CountObjects( JsonObject obj, int cap )
	{
		var count = 1;
		if ( obj["Children"] is not JsonArray children ) return count;

		foreach ( var child in children )
		{
			if ( child is JsonObject childObject ) count += CountObjects( childObject, cap );
			if ( cap > 0 && count > cap ) return count;
		}

		return count;
	}
}
