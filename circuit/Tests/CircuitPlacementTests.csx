/// <summary>
/// The shared placement math the spawner and the tools' ghost both use: the casting rests on the
/// surface facing out of it, at authored scale, and the spawner puts it exactly there.
/// </summary>
public static class CircuitPlacementTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var look = CircuitLooks.Find( "gate.add" );
			if ( look is null || look.ModelPath != CircuitField.Root + "gate.vmdl" ) return "missing authored gate model";
			var surface = new Transform( new Vector3( 10, 20, 30 ), Rotation.LookAt( Vector3.Left ) );
			var placed = CircuitLooks.Place( surface, look );
			var bounds = look.Model().Bounds;
			check.True( bounds.Size.x > 0, "the gate has depth" );
			check.Near( surface.Position, placed.PointToWorld( new Vector3( bounds.Mins.x, 0, 0 ) ), 0.001f, "rear face rests on the surface" );
			check.Near( Vector3.Left, placed.Rotation.Forward, 0.001f, "facing outward" );
			check.Near( Vector3.One, placed.Scale, 0.0001f, "authored scale" );
			check.True( CircuitLooks.Find( "no.such.body" ) is null, "an unknown body is unavailable" );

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
