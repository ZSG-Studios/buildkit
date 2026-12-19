/// <summary>
/// Chip statements run as written: if/elseif/else, while, do-while, for (with step and break),
/// foreach over arrays and tables, switch with fallthrough and default, functions with
/// recursion and return, locals and scoping, compound assignment, ++/--, chained assignment and
/// indexed assignment.
/// </summary>
public static class CircuitChipStatementTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			check.Equal( 2.0, rig.Eval( "@persist R\nX = 5\nif (X < 3) { R = 1 } elseif (X < 10) { R = 2 } else { R = 3 }" ), "elseif branch" );
			check.Equal( 3.0, rig.Eval( "@persist R\nif (0) { R = 1 } elseif (0) { R = 2 } else { R = 3 }" ), "else branch" );
			check.Equal( 10.0, rig.Eval( "@persist R\nwhile (R < 10) { R++ }" ), "while" );
			check.Equal( 1.0, rig.Eval( "@persist R\ndo { R++ } while (0)" ), "do-while runs once" );
			check.Equal( 25.0, rig.Eval( "@persist R\nfor (I = 1, 9, 2) { R += I }" ), "for with step" );
			check.Equal( 6.0, rig.Eval( "@persist R\nfor (I = 3, 1, -1) { R += I }" ), "for counting down" );
			check.Equal( 3.0, rig.Eval( "@persist R\nfor (I = 1, 100) { if (I > 3) { break } R = I }" ), "break" );
			check.Equal( 9.0, rig.Eval( "@persist R\nfor (I = 1, 5) { if (I % 2 == 0) { continue } R += I }" ), "continue" );
			check.Equal( 0.0, rig.Eval( "@persist R\nfor (I = 1, 5, 0) { R++ }" ), "zero step runs nothing" );
			check.Equal( 60.0, rig.Eval( "@persist R\nA = array(10, 20, 30)\nforeach (K, V:number = A) { R += V }" ), "foreach over an array" );
			check.Equal( 6.0, rig.Eval( "@persist R\nA = array(10, 20, 30)\nforeach (K, V:number = A) { R += K }" ), "foreach array keys" );
			check.Equal( 3.0, rig.Eval( "@persist R\nA = array(1, \"x\", 2)\nforeach (K, V:number = A) { R += V }" ), "foreach skips other types" );
			check.Equal( "ab", rig.Eval( "@persist R:string\nT = table()\nT[\"a\", string] = \"x\"\nT[\"b\", string] = \"y\"\nforeach (K:string, V:string = T) { R += K }" ), "foreach over a table" );
			check.Equal( 5.0, rig.Eval( "@persist R\nswitch (2) { case 1, R = 1 break case 2, R = 2 case 3, R += 3 break default, R = 9 }" ), "switch falls through until break" );
			check.Equal( 9.0, rig.Eval( "@persist R\nswitch (7) { case 1, R = 1 break default, R = 9 }" ), "switch default" );
			check.Equal( "b", rig.Eval( "@persist R:string\nswitch (\"y\") { case \"x\", R = \"a\" break case \"y\", R = \"b\" break }" ), "switch on strings" );
			check.Equal( 120.0, rig.Eval( "@persist R\nfunction number fact(N) { if (N <= 1) { return 1 } return N * fact(N - 1) }\nR = fact(5)" ), "recursive function" );
			check.Equal( 7.0, rig.Eval( "@persist R\nfunction add(X, Y) { R = X + Y }\nadd(3, 4)" ), "void function" );
			check.Equal( 12.0, rig.Eval( "@persist R\nfunction number vector:sum() { return This:x() + This:y() + This:z() }\nR = vec(3, 4, 5):sum()" ), "method function on a type" );
			check.Equal( "n", rig.Eval( "@persist R:string\nfunction string f(X) { return \"n\" }\nfunction string f(X:string) { return \"s\" }\nR = f(1)" ), "overloads by argument type" );
			check.Equal( 5.0, rig.Eval( "@persist R\nlocal X = 5\nif (1) { local X = 7 }\nR = X" ), "locals are block scoped" );
			check.Equal( 1.0, rig.Eval( "@persist R\nX = 1\nfunction f() { local X = 9 }\nf()\nR = X" ), "function locals don't leak" );
			check.Equal( 21.0, rig.Eval( "@persist R\nR = 2\nR += 4\nR *= 3\nR -= 2\nR /= 2\nR ^= 2\nR %= 13\nR++\nR--\nR += 9" ), "compound assignment" );
			check.Equal( 3.0, rig.Eval( "@persist R\nA = R = 3" ), "chained assignment" );
			check.Equal( 4.0, rig.Eval( "@persist R\nA = array()\nA[3, number] = 4\nR = A[3, number]" ), "indexed assignment grows the array" );
			check.Equal( 0.0, rig.Eval( "@persist R\nA = array()\nR = A[5, number]" ), "reading past the end gives the default" );

			check.True( CircuitChipTestRig.Errors( "X = 1\nX = \"a\"" ).Contains( "can't assign" ), "a variable keeps its type" );
			check.True( CircuitChipTestRig.Errors( "break" ).Contains( "loop" ), "break outside a loop" );
			check.True( CircuitChipTestRig.Errors( "function number f() { return \"x\" }" ).Contains( "number" ), "return type is checked" );
			check.True( CircuitChipTestRig.Errors( "function number f() { }\nfunction number f() { }" ).Contains( "twice" ), "duplicate function" );
			check.True( CircuitChipTestRig.Errors( "X = nothing()" ).Contains( "There is no function" ), "unknown function" );
			check.True( CircuitChipTestRig.Errors( "X = abs(\"a\")" ).Contains( "abs" ), "wrong argument types" );
			check.True( CircuitChipTestRig.Errors( "X = Y + 1" ).Contains( "Y" ), "undefined variable" );
			check.True( CircuitChipTestRig.Errors( "@inputs A\nA = 1" ).Contains( "input" ), "inputs can't be assigned" );
			check.True( CircuitChipTestRig.Errors( "if (\"x\" + 1 == 2) { }" ).Length > 0, "string + number compared with number" );
			var lines = CircuitChipTestRig.Errors( "X = 1\nY = nope()\nZ = nada()" );
			check.True( lines.Contains( "line 2" ) && lines.Contains( "line 3" ), "every statement's error is listed with its line: " + lines );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
