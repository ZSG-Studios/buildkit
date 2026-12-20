/// <summary>
/// The shared placement math the spawner and the tools' ghost both use: the box rests on the
/// surface facing out of it, scaled down, and the spawner puts it exactly there.
/// </summary>
public static class CircuitPlacementTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var model = CircuitPlacement.BoxModel();
			check.True( model is not null, "the box model loads" );

			var surface = new Transform( new Vector3( 10, 20, 30 ), Rotation.LookAt( Vector3.Left ) );
			var placed = CircuitPlacement.Place( surface, model );
			var half = CircuitPlacement.HalfDepth( model );
			check.True( half > 0, "the box has depth" );
			check.Near( surface.Position + Vector3.Left * half, placed.Position, 0.001f, "it sits half its depth out of the surface" );
			check.Near( Vector3.Left, placed.Rotation.Forward, 0.001f, "facing out of the surface" );
			check.Near( CircuitPlacement.Scale, placed.Scale.x, 0.0001f, "scaled down" );
			check.Near( 25 * CircuitPlacement.Scale, CircuitPlacement.HalfDepth( null ), 0.0001f, "a missing model still gives a size" );

			var spawned = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = surface } );
			var go = rig.Keep( spawned.Object );
			var ghost = CircuitLooks.Place( surface, CircuitLooks.Find( "gate.add" ) );
			check.Near( ghost.Position, go?.WorldPosition ?? Vector3.Zero, 0.01f, "the spawner places it where the ghost is drawn" );

			check.True( CircuitPlacement.IsFinite( Vector3.One ), "a real vector" );
			check.True( !CircuitPlacement.IsFinite( new Vector3( 0, float.PositiveInfinity, 0 ) ), "an infinite one" );
			check.True( !CircuitPlacement.IsFinite( new Rotation( float.NaN, 0, 0, 1 ) ), "a rotation that isn't a number" );
			var tilted = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = new Transform( Vector3.Zero, new Rotation( float.NaN, 0, 0, 1 ) ) } );
			check.Equal( "circuit.refuse.no_surface", tilted.Reason, "the spawner refuses a rotation that isn't a number" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
