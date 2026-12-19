//
// Host only. Chip library: finding entities.
//

/// <summary>
/// Find functions: findInSphere(Center, Radius) and findInBox(Min, Max) return the physics
/// objects there (nearest first, at most MaxFindResults), findPlayers() every player. The
/// search size is capped by MaxFindRange, and each chip may run FindsPerSecond finds; a find
/// over the allowance returns an empty array (check findCanQuery() first).
/// </summary>
public static class CircuitChipFindLib
{
	/// <summary>
	/// Adds the find functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "findInSphere", "vn", "r", ( r, a ) => Sphere( r, (Vector3)a[0], (double)a[1] ), 20 );
		t.Fn( "findInBox", "vv", "r", ( r, a ) => Box( r, (Vector3)a[0], (Vector3)a[1] ), 20 );
		t.Fn( "findPlayers", "", "r", ( r, a ) => Players( r ), 10 );
		t.Fn( "findCanQuery", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Finds.CanTake ) );
	}

	static object Sphere( CircuitChipRuntime runtime, Vector3 center, double radius )
	{
		if ( !CircuitChipEntityLib.IsFinite( center ) || !double.IsFinite( radius ) || radius <= 0 || !runtime.Finds.Take() ) return new CircuitChipArray();

		var range = (float)Math.Min( radius, runtime.Policy.MaxFindRange );
		return Collect( runtime, runtime.Chip.Scene.FindInPhysics( new Sphere( center, range ) ), center );
	}

	static object Box( CircuitChipRuntime runtime, Vector3 min, Vector3 max )
	{
		if ( !CircuitChipEntityLib.IsFinite( min ) || !CircuitChipEntityLib.IsFinite( max ) || !runtime.Finds.Take() ) return new CircuitChipArray();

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

	static CircuitChipArray Collect( CircuitChipRuntime runtime, IEnumerable<GameObject> found, Vector3 center )
	{
		var array = new CircuitChipArray();
		var objects = found
			.Where( x => x.IsValid() )
			.Select( x => x.Root )
			.Where( x => x.IsValid() && !runtime.Holograms.Owns( x ) )
			.Distinct()
			.OrderBy( x => x.WorldPosition.Distance( center ) )
			.Take( runtime.Policy.MaxFindResults );

		foreach ( var go in objects ) array.Items.Add( go );
		runtime.Spend( array.Count );
		return array;
	}
}
