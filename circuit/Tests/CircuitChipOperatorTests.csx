/// <summary>
/// Chip operators: arithmetic (floored modulo, power, divide by zero), comparison, logic,
/// bitwise, ternary and ?:, string joining, vector and angle maths, and type errors for
/// operators that don't fit.
/// </summary>
public static class CircuitChipOperatorTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			check.Equal( 7.0, rig.Num( "1 + 2 * 3" ), "precedence" );
			check.Equal( 9.0, rig.Num( "(1 + 2) * 3" ), "parentheses" );
			check.Equal( -4.0, rig.Num( "-2 ^ 2" ), "unary minus after power" );
			check.Equal( 512.0, rig.Num( "2 ^ 3 ^ 2" ), "power is right associative" );
			check.Equal( 2.0, rig.Num( "-7 % 3" ), "modulo is floored" );
			check.Equal( 0.0, rig.Num( "5 % 0" ), "modulo by zero is 0" );
			check.True( double.IsInfinity( rig.Num( "1 / 0" ) ), "divide by zero is infinite" );
			check.Equal( 1.0, rig.Num( "3 > 2" ), ">" );
			check.Equal( 0.0, rig.Num( "3 < 2" ), "<" );
			check.Equal( 1.0, rig.Num( "2 >= 2 & 2 <= 2" ), ">= <= &" );
			check.Equal( 1.0, rig.Num( "1 == 1 && 2 != 3" ), "== != &&" );
			check.Equal( 1.0, rig.Num( "0 | 5" ), "|" );
			check.Equal( 0.0, rig.Num( "!5" ), "!" );
			check.Equal( 2.0, rig.Num( "6 &&& 3" ), "bit and" );
			check.Equal( 7.0, rig.Num( "6 ||| 3" ), "bit or" );
			check.Equal( 5.0, rig.Num( "6 ^^ 3" ), "bit xor" );
			check.Equal( 8.0, rig.Num( "1 << 3" ), "shift left" );
			check.Equal( 2.0, rig.Num( "8 >> 2" ), "shift right" );
			check.Equal( 4.0, rig.Num( "1 ? 4 : 5" ), "ternary" );
			check.Equal( 5.0, rig.Num( "0 ?: 5" ), "?: gives the right side when the left is false" );
			check.Equal( 3.0, rig.Num( "3 ?: 5" ), "?: keeps a true left side" );
			check.Equal( 1.0, rig.Num( "\"a\" == \"a\"" ), "string equality" );
			check.Equal( 1.0, rig.Num( "vec(1,2,3) == vec(1,2,3)" ), "vector equality" );

			check.Equal( "ab1", rig.Str( "\"a\" + \"b\" + 1" ), "string joining" );
			check.Equal( "2a", rig.Str( "2 + \"a\"" ), "number + string" );

			check.Near( new Vector3( 5, 7, 9 ), rig.Vec( "vec(1,2,3) + vec(4,5,6)" ), 0.001f, "vector add" );
			check.Near( new Vector3( -3, -3, -3 ), rig.Vec( "vec(1,2,3) - vec(4,5,6)" ), 0.001f, "vector subtract" );
			check.Near( new Vector3( 2, 4, 6 ), rig.Vec( "vec(1,2,3) * 2" ), 0.001f, "vector times number" );
			check.Near( new Vector3( 2, 4, 6 ), rig.Vec( "2 * vec(1,2,3)" ), 0.001f, "number times vector" );
			check.Near( new Vector3( 0.5f, 1, 1.5f ), rig.Vec( "vec(1,2,3) / 2" ), 0.001f, "vector divided" );
			check.Near( new Vector3( 4, 10, 18 ), rig.Vec( "vec(1,2,3) * vec(4,5,6)" ), 0.001f, "vector times vector" );
			check.Near( new Vector3( -1, -2, -3 ), rig.Vec( "-vec(1,2,3)" ), 0.001f, "negated vector" );
			check.Near( new Vector3( 30, 60, 0 ), rig.Vec( "vec(ang(10,20,0) * 3)" ), 0.001f, "angle times number" );
			check.Near( new Vector3( 11, 22, 3 ), rig.Vec( "vec(ang(1,2,3) + ang(10,20,0))" ), 0.001f, "angle add" );

			check.True( CircuitChipTestRig.Errors( "X = \"a\" - 1" ).Contains( "-" ), "string minus is a type error" );
			check.True( CircuitChipTestRig.Errors( "X = vec() * \"a\"" ).Length > 0, "vector times string is a type error" );
			check.True( CircuitChipTestRig.Errors( "X = 1 == \"a\"" ).Length > 0, "comparing different types is an error" );
			check.True( CircuitChipTestRig.Errors( "X = -\"a\"" ).Length > 0, "negated string is an error" );
			check.True( CircuitChipTestRig.Errors( "X = 1 ? 2 : \"a\"" ).Length > 0, "ternary branches must match" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
