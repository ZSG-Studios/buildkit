/// <summary>
/// String gates: joining, measuring, case, parts, finding, replacing and number conversion.
/// </summary>
public static class CircuitStringGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var concat = rig.Spawn( "gate.string_concat" );
			rig.Feed( concat, "A", "Hello, " );
			rig.Feed( concat, "B", "world" );
			check.Equal( "Hello, world", CircuitTestRig.Text( concat ), "join" );

			var length = rig.Spawn( "gate.string_length" );
			rig.Feed( length, "A", "four" );
			check.Equal( 4.0, CircuitTestRig.Number( length ), "length" );

			var upper = rig.Spawn( "gate.string_upper" );
			rig.Feed( upper, "A", "MiXed" );
			check.Equal( "MIXED", CircuitTestRig.Text( upper ), "upper" );

			var lower = rig.Spawn( "gate.string_lower" );
			rig.Feed( lower, "A", "MiXed" );
			check.Equal( "mixed", CircuitTestRig.Text( lower ), "lower" );

			var part = rig.Spawn( "gate.string_substring" );
			rig.Feed( part, "Text", "abcdef" );
			rig.Feed( part, "Start", 2.0 );
			rig.Feed( part, "Length", 3.0 );
			check.Equal( "bcd", CircuitTestRig.Text( part ), "part from 2, 3 long" );
			rig.Feed( part, "Length", 0.0 );
			check.Equal( "bcdef", CircuitTestRig.Text( part ), "length 0 takes the rest" );
			rig.Feed( part, "Length", 100.0 );
			check.Equal( "bcdef", CircuitTestRig.Text( part ), "length past the end stops at the end" );
			rig.Feed( part, "Start", 50.0 );
			check.Equal( "", CircuitTestRig.Text( part ), "start past the end is empty" );
			rig.Feed( part, "Start", -3.0 );
			check.Equal( "abcdef", CircuitTestRig.Text( part ), "start before the beginning starts at 1" );

			var find = rig.Spawn( "gate.string_find" );
			rig.Feed( find, "Text", "banana" );
			rig.Feed( find, "Search", "nan" );
			check.Equal( 3.0, CircuitTestRig.Number( find ), "find gives a 1-based position" );
			rig.Feed( find, "Search", "x" );
			check.Equal( 0.0, CircuitTestRig.Number( find ), "not found gives 0" );
			rig.Feed( find, "Search", "" );
			check.Equal( 0.0, CircuitTestRig.Number( find ), "empty search gives 0" );
			rig.Feed( find, "Search", "NAN" );
			check.Equal( 0.0, CircuitTestRig.Number( find ), "find is case sensitive" );

			var replace = rig.Spawn( "gate.string_replace" );
			rig.Feed( replace, "Text", "a-b-c" );
			rig.Feed( replace, "Find", "-" );
			rig.Feed( replace, "With", "+" );
			check.Equal( "a+b+c", CircuitTestRig.Text( replace ), "replace every match" );
			rig.Feed( replace, "Find", "" );
			check.Equal( "a-b-c", CircuitTestRig.Text( replace ), "empty find changes nothing" );

			var equal = rig.Spawn( "gate.string_equal" );
			rig.Feed( equal, "A", "x" );
			rig.Feed( equal, "B", "x" );
			check.True( CircuitTestRig.Bool( equal ), "same text is equal" );
			rig.Feed( equal, "B", "X" );
			check.True( !CircuitTestRig.Bool( equal ), "case matters" );

			var toText = (CircuitNumberToStringGate)rig.Spawn( "gate.number_to_string" );
			rig.Feed( toText, "A", 3.14159 );
			check.Equal( "3.14", CircuitTestRig.Text( toText ), "two decimals by default" );
			toText.Decimals = 0;
			rig.Feed( toText, "A", 2.6 );
			check.Equal( "3", CircuitTestRig.Text( toText ), "no decimals rounds" );
			toText.Decimals = 50;
			check.Equal( 10, toText.Decimals, "decimals clamped" );

			var toNumber = rig.Spawn( "gate.string_to_number" );
			rig.Feed( toNumber, "A", " -1.5 " );
			check.Equal( -1.5, CircuitTestRig.Number( toNumber ), "parses a number" );
			check.True( CircuitTestRig.Bool( toNumber, "Valid" ), "valid when it parsed" );
			rig.Feed( toNumber, "A", "abc" );
			check.Equal( 0.0, CircuitTestRig.Number( toNumber ), "not a number gives 0" );
			check.True( !CircuitTestRig.Bool( toNumber, "Valid" ), "not valid when it didn't parse" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
