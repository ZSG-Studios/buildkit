//
// Host only. Chip library: what a chip on a drone or vehicle needs about the prop it rides on.
//

/// <summary>
/// Drone functions. chassis() is the prop the chip is welded to (the chip itself when it isn't),
/// so a program reads the vehicle rather than the chip, which faces out of whatever surface it
/// sits on. velL() and angVelL() give an object's motion in its own directions (forward, left,
/// up), and dirToWorld / dirToLocal turn a direction between its space and the world's, ignoring
/// position and scale. Reading only: moving things goes through parts or the push functions.
/// </summary>
public static class CircuitDroneLib
{
	/// <summary>
	/// Adds the drone functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "chassis", "", "e", ( r, a ) => Chassis( r.Chip ) );

		t.Method( "e", "velL", "", "v", ( r, a ) => Local( E( a ), CircuitChipEntityLib.Body( E( a ) )?.Velocity ?? Vector3.Zero ) );
		t.Method( "e", "angVelL", "", "v", ( r, a ) => Local( E( a ), CircuitChipEntityLib.Body( E( a ) )?.AngularVelocity ?? Vector3.Zero ) );
		t.Method( "e", "dirToWorld", "v", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldRotation * (Vector3)a[1] : Vector3.Zero );
		t.Method( "e", "dirToLocal", "v", "v", ( r, a ) => Local( E( a ), (Vector3)a[1] ) );
	}

	/// <summary>
	/// The object <paramref name="chip"/> is welded to, else the chip's own.
	/// </summary>
	public static GameObject Chassis( CircuitComponent chip )
	{
		if ( !chip.IsValid() ) return null;
		var welded = CircuitPhysics.Welded( chip );
		return welded.IsValid() ? welded : chip.GameObject;
	}

	static GameObject E( object[] a ) => a[0] as GameObject;

	static Vector3 Local( GameObject entity, Vector3 direction ) =>
		entity.IsValid() ? entity.WorldRotation.Inverse * direction : Vector3.Zero;
}
