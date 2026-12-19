//
// Host only. Chip library: finding entities.
//

/// <summary>
/// Find functions: findInSphere(Center, Radius) and findInBox(Min, Max) return the physics
/// objects there (nearest first, at most MaxFindResults), findPlayers() every player. The
/// search size is capped by MaxFindRange, and each chip may run FindsPerSecond finds. Sphere and
/// box finds are physics queries, so they also count against the owner's and the server's
/// per-tick query budget that sensors share (PhysicsQueriesPerOwnerPerTick, PhysicsQueriesPerTick).
/// A find over any allowance returns an empty array (check findCanQuery() first). A find costs
/// one op per 16 objects the physics query touched, before they are sorted.
/// </summary>
public static class CircuitChipFindLib
{
	/// <summary>
	/// How many raw hits cost one op.
	/// </summary>
	public const int HitsPerOp = 16;

	/// <summary>
	/// Adds the find functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "findInSphere", "vn", "r", ( r, a ) => Sphere( r, (Vector3)a[0], (double)a[1] ), 20 );
		t.Fn( "findInBox", "vv", "r", ( r, a ) => Box( r, (Vector3)a[0], (Vector3)a[1] ), 20 );
		t.Fn( "findPlayers", "", "r", ( r, a ) => Players( r ), 10 );
		t.Fn( "findCanQuery", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Finds.CanTake && CircuitSystem.CanQueryFor( OwnerId( r ) ) ) );
	}

	static Guid OwnerId( CircuitChipRuntime runtime ) => runtime.Chip.IsValid() ? CircuitSystem.OwnerOf( runtime.Chip ) : Guid.Empty;

	static bool TakeQuery( CircuitChipRuntime runtime )
	{
		if ( !runtime.Finds.CanTake || !CircuitSystem.QueryFor( OwnerId( runtime ) ) ) return false;

		runtime.Finds.Take();
		return true;
	}

	static object Sphere( CircuitChipRuntime runtime, Vector3 center, double radius )
	{
		if ( !CircuitChipEntityLib.IsFinite( center ) || !double.IsFinite( radius ) || radius <= 0 || !TakeQuery( runtime ) ) return new CircuitChipArray();

		var range = (float)Math.Min( radius, runtime.Policy.MaxFindRange );
		return Collect( runtime, runtime.Chip.Scene.FindInPhysics( new Sphere( center, range ) ), center );
	}

	static object Box( CircuitChipRuntime runtime, Vector3 min, Vector3 max )
	{
		if ( !CircuitChipEntityLib.IsFinite( min ) || !CircuitChipEntityLib.IsFinite( max ) || !TakeQuery( runtime ) ) return new CircuitChipArray();

		var low = new Vector3( Math.Min( min.x, max.x ), Math.Min( min.y, max.y ), Math.Min( min.z, max.z ) );
		var high = new Vector3( Math.Max( min.x, max.x ), Math.Max( min.y, max.y ), Math.Max( min.z, max.z ) );
		var center = (low + high) / 2;
		var half = (high - low) / 2;
		var reach = runtime.Policy.MaxFindRange / 2;
		half = new Vector3( Math.Min( half.x, reach ), Math.Min( half.y, reach ), Math.Min( half.z, reach ) );

		return Collect( runtime, runtime.Chip.Scene.FindInPhysics( new BBox( center - half, center + half ) ), center );
	}

	static object Players( CircuitChipRuntime runtime )
	{
		if ( !runtime.Finds.Take() ) return new CircuitChipArray();

		var array = new CircuitChipArray();
		foreach ( var player in runtime.Chip.Scene.GetAllComponents<Player>() )
		{
			if ( array.Count >= runtime.Policy.MaxFindResults ) break;
			if ( player.IsValid() ) array.Items.Add( player.GameObject );
		}

		return array;
	}

	/// <summary>
	/// The nearest <c>MaxFindResults</c> distinct roots of <paramref name="found"/>, nearest first.
	/// Charges one op per <see cref="HitsPerOp"/> raw hits first, then keeps only the best K while
	/// walking the hits (no sort of everything).
	/// </summary>
	public static CircuitChipArray Collect( CircuitChipRuntime runtime, IEnumerable<GameObject> found, Vector3 center )
	{
		var hits = found as ICollection<GameObject> ?? found.ToList();
		runtime.Spend( (hits.Count + HitsPerOp - 1) / HitsPerOp );

		var array = new CircuitChipArray();
		if ( runtime.Halted ) return array;

		var keep = Math.Max( 0, runtime.Policy.MaxFindResults );
		var best = new List<GameObject>( Math.Min( keep, hits.Count ) );
		var distances = new List<float>( Math.Min( keep, hits.Count ) );
		var seen = new HashSet<GameObject>();
		foreach ( var hit in hits )
		{
			if ( !hit.IsValid() ) continue;

			var root = hit.Root;
			if ( !root.IsValid() || !seen.Add( root ) || runtime.Holograms.Owns( root ) ) continue;
			// A root waiting to be removed (by any addon's removal queue) isn't found.
			if ( CircuitLimits.IsPendingRoot( root ) ) continue;

			var distance = root.WorldPosition.DistanceSquared( center );
			if ( best.Count >= keep && (keep == 0 || distance >= distances[best.Count - 1]) ) continue;

			var at = best.Count;
			while ( at > 0 && distances[at - 1] > distance ) at--;
			best.Insert( at, root );
			distances.Insert( at, distance );
			if ( best.Count > keep )
			{
				best.RemoveAt( best.Count - 1 );
				distances.RemoveAt( distances.Count - 1 );
			}
		}

		foreach ( var go in best ) array.Items.Add( go );
		runtime.Spend( array.Count );
		return array;
	}
}
