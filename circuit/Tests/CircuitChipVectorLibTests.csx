/// <summary>
/// The vector and angle libraries: constructors, components and setters, length and
/// distance, dot and cross, rotation, conversions between vectors and angles, rounding, clamp
/// and lerp, angnorm, and vector/angle operators.
/// </summary>
public static class CircuitChipVectorLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			check.Near( Vector3.Zero, rig.Vec( "vec()" ), 0.001f, "vec()" );
			check.Near( new Vector3( 2 ), rig.Vec( "vec(2)" ), 0.001f, "vec(n)" );
			check.Near( new Vector3( 1, 2, 3 ), rig.Vec( "vec(1, 2, 3)" ), 0.001f, "vec(x, y, z)" );
			check.Near( new Vector3( 1, 2, 3 ), rig.Vec( "vec(ang(1, 2, 3))" ), 0.001f, "vec(angle) copies the components, like E2" );
			check.Equal( 2.0, rig.Num( "vec(1, 2, 3):y()" ), "y" );
			check.Equal( 1.0, rig.Num( "vec(1, 2, 3):x()" ), "x" );
			check.Equal( 3.0, rig.Num( "vec(1, 2, 3):z()" ), "z" );
			check.Near( new Vector3( 9, 2, 3 ), rig.Vec( "vec(1, 2, 3):setX(9)" ), 0.001f, "setX" );
			check.Near( new Vector3( 1, 9, 3 ), rig.Vec( "vec(1, 2, 3):setY(9)" ), 0.001f, "setY" );
			check.Near( new Vector3( 1, 2, 9 ), rig.Vec( "vec(1, 2, 3):setZ(9)" ), 0.001f, "setZ" );
			check.Near( 5f, (float)rig.Num( "vec(3, 4, 0):length()" ), 0.001f, "length" );
			check.Near( 25f, (float)rig.Num( "vec(3, 4, 0):length2()" ), 0.001f, "length2" );
			check.Near( 5f, (float)rig.Num( "vec(3, 4, 0):distance(vec())" ), 0.001f, "distance" );
			check.Near( 25f, (float)rig.Num( "vec(3, 4, 0):distance2(vec())" ), 0.001f, "distance2" );
			check.Near( new Vector3( 0.6f, 0.8f, 0 ), rig.Vec( "vec(3, 4, 0):normalized()" ), 0.001f, "normalized" );
			check.Near( Vector3.Zero, rig.Vec( "vec():normalized()" ), 0.001f, "normalizing zero gives zero" );
			check.Near( 32f, (float)rig.Num( "vec(1, 2, 3):dot(vec(4, 5, 6))" ), 0.001f, "dot" );
			check.Near( new Vector3( 0, 0, 1 ), rig.Vec( "vec(1, 0, 0):cross(vec(0, 1, 0))" ), 0.001f, "cross" );
			check.Near( new Vector3( 0, 1, 0 ), rig.Vec( "vec(1, 0, 0):rotate(ang(0, 90, 0))" ), 0.001f, "rotate by yaw" );
			check.Near( 90f, (float)rig.Num( "vec(0, 1, 0):toAngle():yaw()" ), 0.001f, "toAngle" );
			check.Near( new Vector3( 1, 3, -2 ), rig.Vec( "vec(1.2, 2.6, -2.4):round()" ), 0.001f, "round" );
			check.Near( new Vector3( 1.2f, 2.6f, -2.4f ), rig.Vec( "vec(1.24, 2.56, -2.44):round(1)" ), 0.001f, "round to decimals" );
			check.Near( new Vector3( 1, 3, -2 ), rig.Vec( "round(vec(1.2, 2.6, -2.4))" ), 0.001f, "round function" );
			check.Near( new Vector3( 0, 5, 2 ), rig.Vec( "clamp(vec(-1, 9, 2), vec(0), vec(5))" ), 0.001f, "clamp" );
			check.Near( new Vector3( 5, 10, 0 ), rig.Vec( "lerp(vec(0, 0, 0), vec(10, 20, 0), 0.5)" ), 0.001f, "lerp" );

			check.Near( new Vector3( 5, 7, 9 ), rig.Vec( "vec(1, 2, 3) + vec(4, 5, 6)" ), 0.001f, "vector +" );
			check.Near( new Vector3( 2, 4, 6 ), rig.Vec( "vec(1, 2, 3) * 2" ), 0.001f, "vector * number" );
			check.Near( new Vector3( 2, 4, 6 ), rig.Vec( "2 * vec(1, 2, 3)" ), 0.001f, "number * vector" );
			check.Near( new Vector3( -1, -2, -3 ), rig.Vec( "-vec(1, 2, 3)" ), 0.001f, "negate" );
			check.Near( new Vector3( 4, 10, 18 ), rig.Vec( "vec(1, 2, 3) * vec(4, 5, 6)" ), 0.001f, "vector * vector is per component" );
			check.Equal( 1.0, rig.Num( "vec(1, 2, 3) == vec(1, 2, 3)" ), "vector ==" );

			check.Equal( 0.0, rig.Num( "ang():yaw()" ), "ang()" );
			check.Equal( 5.0, rig.Num( "ang(5):roll()" ), "ang(n)" );
			check.Equal( 1.0, rig.Num( "ang(1, 2, 3):pitch()" ), "pitch" );
			check.Equal( 2.0, rig.Num( "ang(1, 2, 3):yaw()" ), "yaw" );
			check.Equal( 3.0, rig.Num( "ang(1, 2, 3):roll()" ), "roll" );
			check.Equal( 2.0, rig.Num( "ang(vec(1, 2, 3)):yaw()" ), "ang(vector) copies the components" );
			check.Equal( 9.0, rig.Num( "ang(1, 2, 3):setPitch(9):pitch()" ), "setPitch" );
			check.Equal( 9.0, rig.Num( "ang(1, 2, 3):setYaw(9):yaw()" ), "setYaw" );
			check.Equal( 9.0, rig.Num( "ang(1, 2, 3):setRoll(9):roll()" ), "setRoll" );
			check.Near( new Vector3( 0, 1, 0 ), rig.Vec( "ang(0, 90, 0):forward()" ), 0.001f, "forward" );
			check.Near( new Vector3( 0, 0, 1 ), rig.Vec( "ang():up()" ), 0.001f, "up" );
			check.Near( new Vector3( 0, -1, 0 ), rig.Vec( "ang():right()" ), 0.001f, "right" );
			check.Near( 90f, (float)rig.Num( "ang(0, 45, 0):rotate(ang(0, 45, 0)):yaw()" ), 0.001f, "rotate" );
			check.Equal( 3.0, rig.Num( "ang(1.2, 2.6, -2.4):round():yaw()" ), "angle round" );
			check.Near( new Vector3( 1, 2, 3 ), rig.Vec( "ang(1, 2, 3):toVector()" ), 0.001f, "toVector" );
			check.Equal( -90.0, rig.Num( "angnorm(270)" ), "angnorm number" );
			check.Equal( 170.0, rig.Num( "angnorm(-190)" ), "angnorm negative" );
			check.Equal( -10.0, rig.Num( "angnorm(ang(0, 350, 0)):yaw()" ), "angnorm angle" );
			check.Equal( 4.0, rig.Num( "(ang(1, 2, 3) + ang(1, 2, 3)):yaw()" ), "angle +" );
			check.Equal( 6.0, rig.Num( "(ang(1, 2, 3) * 2):roll()" ), "angle * number" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
