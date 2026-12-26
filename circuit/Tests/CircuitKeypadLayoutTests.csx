/// <summary>Hit the same raised planes that the local physical keys use.</summary>
public static class CircuitKeypadLayoutTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			// Away from the player: the engine sweeps a collider without a body to its new place within one tick, and
			// one that passes a player on the way throws them. A placed keypad has a body.
			var at = new Vector3( 0, 0, 2000 );
			var go = rig.Object( "keypad_layout_test", at );
			var straight = new Ray( at + Vector3.Forward * 40f, -Vector3.Forward );
			check.True( CircuitKeypadLayout.Pick( go, straight ) == -1, "no housing" );
			var box = go.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 2, 14, 20 );
			Exercise( go, check );
			box.Center = new Vector3( -1, 2, 3 );
			box.Scale = new Vector3( 3, 12, 10 );
			go.WorldTransform = new Transform( at + new Vector3( 30, -20, 55 ), new Angles( 28, 73, 41 ).ToRotation(), new Vector3( 2f, 0.6f, 1.25f ) );
			Exercise( go, check );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void Exercise( GameObject go, CircuitCheck check )
	{
		var face = CircuitKeypadLayout.Surface( go );
		var normal = face.Rotation.Forward;
		for ( var key = 0; key < 14; key++ )
		{
			var top = face.PointToWorld( CircuitKeypadLayout.Centre( key ) );
			var direction = (face.Rotation.Right * 0.3f - normal).Normal;
			var ray = new Ray( top - direction * 60f, direction );
			check.True( CircuitKeypadLayout.Pick( go, ray ) == key, "oblique cap " + key );
		}
		var one = face.PointToWorld( new Vector3( 1f, -0.306f, 0.234f ) );
		check.True( CircuitKeypadLayout.Pick( go, new Ray( one + normal * 20f, -normal ) ) == 1, "one at upper left" );
		check.True( CircuitKeypadLayout.Pick( go, new Ray( one - normal * 20f, normal ) ) == -1, "back" );
		check.True( CircuitKeypadLayout.Pick( go, new Ray( one + normal, normal ) ) == -1, "facing away" );
		var gap = face.PointToWorld( new Vector3( 1f, -0.153f, 0.234f ) );
		check.True( CircuitKeypadLayout.Pick( go, new Ray( gap + normal * 20f, -normal ) ) == -1, "between caps" );
		var display = face.PointToWorld( CircuitKeypadLayout.Centre( 14 ) );
		check.True( CircuitKeypadLayout.Pick( go, new Ray( display + normal * 20f, -normal ) ) == -1, "display" );
	}
}
