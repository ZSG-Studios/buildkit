/// <summary>
/// The string library: 1-based positions, sub/left/right/index, find and replace, trimming,
/// explode, conversions and format, and the MaxStringLength cap.
/// </summary>
public static class CircuitChipStringLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			check.Equal( 5.0, rig.Num( "\"hello\":length()" ), "length" );
			check.Equal( "HELLO", rig.Str( "\"hello\":upper()" ), "upper" );
			check.Equal( "hello", rig.Str( "\"HeLLo\":lower()" ), "lower" );
			check.Equal( "llo", rig.Str( "\"hello\":sub(3)" ), "sub from" );
			check.Equal( "ell", rig.Str( "\"hello\":sub(2, 4)" ), "sub range" );
			check.Equal( "lo", rig.Str( "\"hello\":sub(-2)" ), "negative start counts from the end" );
			check.Equal( "", rig.Str( "\"hello\":sub(9, 12)" ), "sub past the end" );
			check.Equal( "he", rig.Str( "\"hello\":left(2)" ), "left" );
			check.Equal( "lo", rig.Str( "\"hello\":right(2)" ), "right" );
			check.Equal( "e", rig.Str( "\"hello\":index(2)" ), "index" );
			check.Equal( "e", rig.Str( "\"hello\"[2]" ), "indexing a string" );
			check.Equal( 3.0, rig.Num( "\"hello\":find(\"l\")" ), "find" );
			check.Equal( 4.0, rig.Num( "\"hello\":find(\"l\", 4)" ), "find from" );
			check.Equal( 0.0, rig.Num( "\"hello\":find(\"z\")" ), "find misses with 0" );
			check.Equal( "heLLo", rig.Str( "\"hello\":replace(\"l\", \"L\")" ), "replace every match" );
			check.Equal( "hello", rig.Str( "\"hello\":replace(\"\", \"L\")" ), "replacing nothing changes nothing" );
			check.Equal( "a b", rig.Str( "\"  a b  \":trim()" ), "trim" );
			check.Equal( "a  ", rig.Str( "\"  a  \":trimLeft()" ), "trimLeft" );
			check.Equal( "  a", rig.Str( "\"  a  \":trimRight()" ), "trimRight" );
			check.Equal( "olleh", rig.Str( "\"hello\":reverse()" ), "reverse" );
			check.Equal( "ababab", rig.Str( "\"ab\":repeat(3)" ), "repeat" );
			check.Equal( "", rig.Str( "\"ab\":repeat(-1)" ), "repeat negative" );
			check.Equal( 3.0, rig.Num( "\"a,b,c\":explode(\",\"):count()" ), "explode count" );
			check.Equal( "b", rig.Str( "\"a,b,c\":explode(\",\")[2, string]" ), "explode parts" );
			check.Equal( 5.0, rig.Num( "\"hello\":explode(\"\"):count()" ), "explode with no separator gives characters" );
			policy.MaxCollectionItems = 3;
			check.Equal( 3.0, rig.Num( "\"abcdef\":explode(\"\"):count()" ), "explode into characters stops at MaxCollectionItems" );
			check.Equal( 3.0, rig.Num( "\"a,b,c,d,e\":explode(\",\"):count()" ), "and so does splitting" );
			check.Equal( "c", rig.Str( "\"a,b,c,d,e\":explode(\",\")[3, string]" ), "keeping the first parts whole" );
			check.Equal( "c", rig.Str( "\"a,b,c\":explode(\",\")[3, string]" ), "exactly the cap keeps the last part" );
			policy.Reset();
			check.Equal( 1.0, rig.Num( "\"hello\":startsWith(\"he\")" ), "startsWith" );
			check.Equal( 0.0, rig.Num( "\"hello\":endsWith(\"he\")" ), "endsWith" );
			check.Equal( 12.5, rig.Num( "\"12.5\":toNumber()" ), "toNumber" );
			check.Equal( 255.0, rig.Num( "\"ff\":toNumber(16)" ), "toNumber in base 16" );
			check.Equal( 0.0, rig.Num( "\"abc\":toNumber()" ), "bad numbers give 0" );
			check.Equal( 42.0, rig.Num( "toNumber(\"42\")" ), "toNumber function" );
			check.Equal( 104.0, rig.Num( "\"hello\":toByte()" ), "toByte" );
			check.Equal( 101.0, rig.Num( "\"hello\":toByte(2)" ), "toByte at" );
			check.Equal( -1.0, rig.Num( "\"\":toByte()" ), "toByte of empty" );
			check.Equal( 104.0, rig.Num( "toByte(\"h\")" ), "toByte function" );
			check.Equal( "A", rig.Str( "toChar(65)" ), "toChar" );
			check.Equal( "a=1 b=x", rig.Str( "format(\"a=%d b=%s\", 1, \"x\")" ), "format" );
			check.Equal( "2.50", rig.Str( "format(\"%.2f\", 2.5)" ), "format decimals" );
			check.Equal( "[  7|ff|-03|ab   ]", rig.Str( "format(\"[%3d|%x|%03d|%-5s]\", 7, 255, -3, \"ab\")" ), "format widths, hex and padding" );
			check.Equal( "100% %q", rig.Str( "format(\"%d%% %q\", 100)" ), "%% and unknown codes" );
			check.Equal( "3", rig.Str( "toString(3)" ), "toString of whole numbers has no decimals" );
			check.Equal( "ab3", rig.Str( "\"ab\" + 3" ), "strings join numbers" );

			policy.MaxStringLength = 64;
			var below = rig.Chip( "@persist R:string\nR = \"x\":repeat(63)" );
			var exact = rig.Chip( "@persist R:string\nR = \"x\":repeat(64)" );
			check.True( below.Running && exact.Running, "repeat accepts the exact limit" );
			if ( below.Running && exact.Running )
				check.Equal( 1, CircuitChipTestRig.Runtime( exact ).Quota.TickOps - CircuitChipTestRig.Runtime( below ).Quota.TickOps,
					"repeat charges one extra op at 64 characters" );

			policy.MaxStringLength = 10;
			check.Equal( "ababababab", rig.Str( "\"ab\":repeat(5.9)" ), "repeat floors before checking the character limit" );
			check.Equal( "", rig.Str( "\"\":repeat(10)" ), "empty repeat avoids division" );
			var oversized = rig.Chip( "@persist R:string\nR = \"ab\":repeat(4611686018427387904)" );
			check.True( !oversized.Running && CircuitChipTestRig.Error( oversized ).Contains( "String longer than 10 characters" ),
				"repeat refuses an overflowing length with the normal string error" );
			var big = rig.Chip( "@persist R:string\nR = \"abc\":repeat(100)" );
			check.True( CircuitChipTestRig.Error( big ).Length > 0, "a result over MaxStringLength halts the chip" );
			var joined = rig.Chip( "@persist R:string\nwhile (1) { R += \"abcdef\" }" );
			check.True( CircuitChipTestRig.Error( joined ).Length > 0, "joining past the cap halts too" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
