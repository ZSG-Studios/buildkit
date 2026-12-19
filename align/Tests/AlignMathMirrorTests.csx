/// <summary>
/// AlignMath's reflections and mirror.
/// </summary>
public static class AlignMathMirrorTests
{
	public static string Run()
	{
		var check = new AlignCheck();

		check.Near( new Vector3( -3, 4, 5 ), AlignMath.ReflectPoint( new Vector3( 3, 4, 5 ), Vector3.Zero, Vector3.Forward ), 0.0001f, "reflect across x = 0" );
		check.Near( new Vector3( 17, 4, 5 ), AlignMath.ReflectPoint( new Vector3( 3, 4, 5 ), new Vector3( 10, 99, 99 ), Vector3.Forward * 5 ), 0.0001f, "reflect across x = 10 with a long normal" );
		check.Near( new Vector3( 1, -2, 3 ), AlignMath.ReflectVector( new Vector3( 1, 2, 3 ), Vector3.Left ), 0.0001f, "reflect a direction" );

		var start = new Transform( new Vector3( 20, 5, 3 ), Rotation.From( 10, 30, 0 ) );
		var mirrored = AlignMath.Mirror( start, new Vector3( 0, 0, 0 ), Vector3.Forward );
		check.Near( new Vector3( -20, 5, 3 ), mirrored.Position, 0.001f, "position reflected" );
		check.Near( AlignMath.ReflectVector( start.Rotation.Forward, Vector3.Forward ), mirrored.Rotation.Forward, 0.001f, "forward reflected" );
		check.Near( AlignMath.ReflectVector( start.Rotation.Up, Vector3.Forward ), mirrored.Rotation.Up, 0.001f, "up reflected" );
		check.Near( 1f, mirrored.Rotation.Forward.Length, 0.0001f, "still a proper rotation" );
		AlignTestAsserts.Same( check, start, AlignMath.Mirror( mirrored, Vector3.Zero, Vector3.Forward ), "mirroring twice gives the start back" );

		var onPlane = new Transform( new Vector3( 0, 7, 0 ) );
		check.Near( onPlane.Position, AlignMath.Mirror( onPlane, Vector3.Zero, Vector3.Forward ).Position, 0.0001f, "a prop on the plane stays put" );
		AlignTestAsserts.Same( check, start, AlignMath.Mirror( start, Vector3.Zero, Vector3.Zero ), "no normal, no mirror" );

		var tilted = AlignMath.Mirror( new Transform( new Vector3( 10, 0, 0 ) ), Vector3.Zero, new Vector3( 1, 1, 0 ) );
		check.Near( new Vector3( 0, -10, 0 ), tilted.Position, 0.001f, "across a diagonal plane" );

		return check.Result();
	}
}
