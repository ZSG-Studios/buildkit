/// <summary>
/// The number library: rounding, roots and logs, min/max/clamp, trig in degrees and radians,
/// constants, random ranges and bitwise functions, with Expression 2's results.
/// </summary>
public static class CircuitChipNumberLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			check.Equal( 3.0, rig.Num( "abs(-3)" ), "abs" );
			check.Equal( 3.0, rig.Num( "ceil(2.1)" ), "ceil" );
			check.Equal( -3.0, rig.Num( "floor(-2.1)" ), "floor" );
			check.Equal( 3.0, rig.Num( "round(2.5)" ), "round half away from zero" );
			check.Near( 2.35f, (float)rig.Num( "round(2.346, 2)" ), 0.001f, "round to decimals" );
			check.Equal( -2.0, rig.Num( "int(-2.7)" ), "int truncates" );
			check.Near( 0.25f, (float)rig.Num( "frac(3.25)" ), 0.001f, "frac" );
			check.Equal( 4.0, rig.Num( "sqrt(16)" ), "sqrt" );
			check.Near( 3f, (float)rig.Num( "cbrt(27)" ), 0.001f, "cbrt" );
			check.Near( 2.7182817f, (float)rig.Num( "exp(1)" ), 0.001f, "exp" );
			check.Near( 1f, (float)rig.Num( "ln(e())" ), 0.001f, "ln" );
			check.Equal( 3.0, rig.Num( "log2(8)" ), "log2" );
			check.Equal( 2.0, rig.Num( "log10(100)" ), "log10" );
			check.Near( 3f, (float)rig.Num( "log(27, 3)" ), 0.001f, "log with base" );
			check.Equal( 2.0, rig.Num( "mod(-7, 3)" ), "mod is never negative for a positive divisor" );
			check.Equal( 1.0, rig.Num( "min(3, 1)" ), "min" );
			check.Equal( 4.0, rig.Num( "min(5, 4, 9)" ), "min of three" );
			check.Equal( 9.0, rig.Num( "max(5, 4, 9)" ), "max" );
			check.Equal( 5.0, rig.Num( "clamp(7, 0, 5)" ), "clamp" );
			check.Equal( 1.0, rig.Num( "inrange(3, 1, 5)" ), "inrange" );
			check.Equal( 0.0, rig.Num( "inrange(6, 1, 5)" ), "out of range" );
			check.Equal( -1.0, rig.Num( "sign(-4)" ), "sign" );
			check.Equal( 0.0, rig.Num( "sign(0)" ), "sign of 0" );
			check.Equal( 15.0, rig.Num( "lerp(10, 20, 0.5)" ), "lerp" );
			check.Equal( 1.0, rig.Num( "isnan(0 / 0)" ), "isnan" );
			check.Equal( 1.0, rig.Num( "isinf(inf())" ), "isinf" );
			check.Near( 3.1415927f, (float)rig.Num( "pi()" ), 0.001f, "pi" );
			check.Near( 3.1415927f, (float)rig.Num( "toRad(180)" ), 0.001f, "toRad" );
			check.Near( 180f, (float)rig.Num( "toDeg(pi())" ), 0.001f, "toDeg" );
			check.Near( 1f, (float)rig.Num( "sin(90)" ), 0.001f, "sin takes degrees" );
			check.Near( -1f, (float)rig.Num( "cos(180)" ), 0.001f, "cos" );
			check.Near( 1f, (float)rig.Num( "tan(45)" ), 0.001f, "tan" );
			check.Near( 30f, (float)rig.Num( "asin(0.5)" ), 0.001f, "asin gives degrees" );
			check.Near( 60f, (float)rig.Num( "acos(0.5)" ), 0.001f, "acos" );
			check.Near( 45f, (float)rig.Num( "atan(1)" ), 0.001f, "atan" );
			check.Near( 135f, (float)rig.Num( "atan(1, -1)" ), 0.001f, "atan(y, x)" );
			check.Near( 1f, (float)rig.Num( "sinr(pi() / 2)" ), 0.001f, "sinr takes radians" );
			check.Near( -1f, (float)rig.Num( "cosr(pi())" ), 0.001f, "cosr" );
			check.Near( 1f, (float)rig.Num( "tanr(pi() / 4)" ), 0.001f, "tanr" );
			check.Near( 0.5235988f, (float)rig.Num( "asinr(0.5)" ), 0.001f, "asinr" );
			check.Near( 1.0471976f, (float)rig.Num( "acosr(0.5)" ), 0.001f, "acosr" );
			check.Near( 0.7853982f, (float)rig.Num( "atanr(1)" ), 0.001f, "atanr" );
			check.Near( 2.3561945f, (float)rig.Num( "atanr(1, -1)" ), 0.001f, "atanr(y, x)" );
			check.Near( 1.1752012f, (float)rig.Num( "sinh(1)" ), 0.001f, "sinh" );
			check.Near( 1.5430806f, (float)rig.Num( "cosh(1)" ), 0.001f, "cosh" );
			check.Near( 0.7615942f, (float)rig.Num( "tanh(1)" ), 0.001f, "tanh" );

			check.Equal( 1.0, rig.Num( "(random() >= 0) & (random() < 1)" ), "random in [0, 1)" );
			check.Equal( 1.0, rig.Num( "inrange(random(5), 0, 5)" ), "random(max)" );
			check.Equal( 1.0, rig.Num( "inrange(random(5, 6), 5, 6)" ), "random(min, max)" );
			var ints = rig.Num( "R = 1\nfor (I = 1, 50) { X = randint(3, 4)\nif ((X != 3) & (X != 4)) { R = 0 } }\nR = R" );
			check.Equal( 1.0, ints, "randint gives whole numbers in range" );
			check.Equal( 1.0, rig.Num( "inrange(randint(3), 1, 3) & (frac(randint(3)) == 0)" ), "randint(max)" );

			check.Equal( 2.0, rig.Num( "bAnd(6, 3)" ), "bAnd" );
			check.Equal( 7.0, rig.Num( "bOr(6, 3)" ), "bOr" );
			check.Equal( 5.0, rig.Num( "bXor(6, 3)" ), "bXor" );
			check.Equal( -7.0, rig.Num( "bNot(6)" ), "bNot" );
			check.Equal( 24.0, rig.Num( "bShl(6, 2)" ), "bShl" );
			check.Equal( 1.0, rig.Num( "bShr(6, 2)" ), "bShr" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
