/// <summary>
/// Vector and angle gates: making, splitting and the vector maths.
/// </summary>
public static class CircuitVectorGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var a = new Vector3( 1, 2, 3 );
			var b = new Vector3( 4, -5, 6 );

			var compose = rig.Spawn( "gate.vector_compose" );
			rig.Feed( compose, "X", 1.0 );
			rig.Feed( compose, "Y", 2.0 );
			rig.Feed( compose, "Z", 3.0 );
			check.Near( a, CircuitTestRig.Vector( compose ), 0.0001f, "make vector" );

			var split = rig.Spawn( "gate.vector_split" );
			rig.Feed( split, "In", b );
			check.Equal( 4.0, CircuitTestRig.Number( split, "X" ), "split X" );
			check.Equal( -5.0, CircuitTestRig.Number( split, "Y" ), "split Y" );
			check.Equal( 6.0, CircuitTestRig.Number( split, "Z" ), "split Z" );

			check.Near( a + b, Pair( rig, "gate.vector_add", a, b ), 0.0001f, "vector add" );
			check.Near( a - b, Pair( rig, "gate.vector_subtract", a, b ), 0.0001f, "vector subtract" );
			check.Near( Vector3.Cross( a, b ), Pair( rig, "gate.vector_cross", a, b ), 0.0001f, "cross product" );

			var dot = rig.Spawn( "gate.vector_dot" );
			rig.Feed( dot, "A", a );
			rig.Feed( dot, "B", b );
			check.Near( 12, (float)CircuitTestRig.Number( dot ), 0.0001f, "dot product" );

			var distance = rig.Spawn( "gate.vector_distance" );
			rig.Feed( distance, "A", Vector3.Zero );
			rig.Feed( distance, "B", new Vector3( 3, 4, 0 ) );
			check.Near( 5, (float)CircuitTestRig.Number( distance ), 0.0001f, "distance" );

			var scale = rig.Spawn( "gate.vector_scale" );
			rig.Feed( scale, "Vector", a );
			rig.Feed( scale, "Scale", 2.0 );
			check.Near( a * 2, CircuitTestRig.Vector( scale ), 0.0001f, "scale" );

			var length = rig.Spawn( "gate.vector_length" );
			rig.Feed( length, "A", new Vector3( 0, 3, 4 ) );
			check.Near( 5, (float)CircuitTestRig.Number( length ), 0.0001f, "length" );

			var normalize = rig.Spawn( "gate.vector_normalize" );
			rig.Feed( normalize, "A", new Vector3( 0, 0, 10 ) );
			check.Near( Vector3.Up, CircuitTestRig.Vector( normalize ), 0.0001f, "normalize" );
			rig.Feed( normalize, "A", Vector3.Zero );
			check.Near( Vector3.Zero, CircuitTestRig.Vector( normalize ), 0.0001f, "normalize of zero is zero" );

			var makeAngle = rig.Spawn( "gate.angle_compose" );
			rig.Feed( makeAngle, "Pitch", 10.0 );
			rig.Feed( makeAngle, "Yaw", 20.0 );
			rig.Feed( makeAngle, "Roll", 30.0 );
			check.Equal( new Angles( 10, 20, 30 ), makeAngle.Output( "Out" ).Angle, "make angle" );

			var splitAngle = rig.Spawn( "gate.angle_split" );
			rig.Feed( splitAngle, "In", new Angles( -5, 90, 1 ) );
			check.Equal( -5.0, CircuitTestRig.Number( splitAngle, "Pitch" ), "split pitch" );
			check.Equal( 90.0, CircuitTestRig.Number( splitAngle, "Yaw" ), "split yaw" );
			check.Equal( 1.0, CircuitTestRig.Number( splitAngle, "Roll" ), "split roll" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static Vector3 Pair( CircuitTestRig rig, string id, Vector3 a, Vector3 b )
	{
		var gate = rig.Spawn( id );
		rig.Feed( gate, "A", a );
		rig.Feed( gate, "B", b );
		return CircuitTestRig.Vector( gate );
	}
}
