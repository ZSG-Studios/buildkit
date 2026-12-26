/// <summary>Expected values from real catalogue components, with exact gate membership.</summary>
public static class CircuitGateTruthTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var covered = new HashSet<string>();
		try
		{
			// The wired cases allow one step, so the time budgets must not depend on the PC.
			rig.DriveClock( 0.001 );
			rig.Run( 1, 0 );
			Numeric( check, rig, covered );
			Logic( check, rig, covered );
			PlayerFilter( check, rig, covered );
			Stateful( check, rig, covered );
			Vectors( check, rig, covered );
			Strings( check, rig, covered );
			NewGates( check, rig, covered );
			WiredGates( check, rig );

			var catalog = CircuitCatalog.Gates().Select( gate => gate.Id ).ToList();
			check.Equal( catalog.Count, covered.Count, "unique gates with expected values" );
			foreach ( var id in catalog )
				check.True( covered.Contains( id ), id + " has an expected-value case" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void NewGates( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		var remap = Spawn( rig, covered, "remap" );
		Drive( check, remap, "In", new[] { Number( 25 ) } );
		Expect( check, remap, "Out", Number( 0.25 ) );

		// With one number in the range, the roll has one answer.
		var random = (CircuitRandomGate)Spawn( rig, covered, "random" );
		random.Min = 7;
		random.Max = 7;
		Drive( check, random, "Trigger", new[] { CircuitValue.Of( true ) } );
		Expect( check, random, "Out", Number( 7 ) );
		// Every roll is a whole number inside the limits, and both ends come up.
		random.Min = 10;
		random.Max = 12;
		var seen = new HashSet<double>();
		for ( var roll = 0; roll < 100; roll++ )
		{
			Drive( check, random, "Trigger", new[] { CircuitValue.Of( false ) } );
			Drive( check, random, "Trigger", new[] { CircuitValue.Of( true ) } );
			var got = random.Output( "Out" ).Number;
			check.True( got == 10 || got == 11 || got == 12, "gate.random Out within its limits: " + got );
			seen.Add( got );
		}
		check.True( seen.Contains( 10 ) && seen.Contains( 12 ), "gate.random reaches both limits" );

		var change = Spawn( rig, covered, "on_change" );
		Drive( check, change, "In", new[] { Number( 5 ) } );
		Drive( check, change, "In", new[] { Number( 9 ) } );
		Expect( check, change, "Changed", CircuitValue.Of( true ) );
		Expect( check, change, "Previous", Number( 5 ) );

		var smooth = Spawn( rig, covered, "smooth" );
		Drive( check, smooth, "In", new[] { Number( 4 ) } );
		smooth.RunThink( 0.5f );
		Expect( check, smooth, "Out", Number( 0.5 ) );
		Expect( check, smooth, "Arrived", CircuitValue.Of( false ) );
		smooth.RunThink( 10 );
		Expect( check, smooth, "Out", Number( 4 ) );
		Expect( check, smooth, "Arrived", CircuitValue.Of( true ) );

		var sequencer = Spawn( rig, covered, "sequencer" );
		Drive( check, sequencer, "Next", new[] { CircuitValue.Of( true ) } );
		Expect( check, sequencer, "Out1", CircuitValue.Of( true ) );
		Expect( check, sequencer, "Step", Number( 1 ) );
		Drive( check, sequencer, "Next", new[] { CircuitValue.Of( false ) } );
		Drive( check, sequencer, "Next", new[] { CircuitValue.Of( true ) } );
		Expect( check, sequencer, "Out1", CircuitValue.Of( false ) );
		Expect( check, sequencer, "Out2", CircuitValue.Of( true ) );
		Expect( check, sequencer, "Step", Number( 2 ) );

		var list = Spawn( rig, covered, "list" );
		Drive( check, list, "List", new[] { CircuitValue.ArrayOf( new[] { Number( 5 ), Number( 7 ) } ) } );
		Expect( check, list, "Count", Number( 2 ) );
		Expect( check, list, "Item", Number( 5 ) );

		// Look At reads only what is wired.
		var from = rig.Spawn( "gate.vector_compose" );
		var to = rig.Spawn( "gate.vector_compose" );
		Drive( check, from, "X Y Z", new[] { Number( 0 ), Number( 0 ), Number( 0 ) } );
		Drive( check, to, "X Y Z", new[] { Number( 0 ), Number( 100 ), Number( 0 ) } );
		var look = Spawn( rig, covered, "look_at" );
		rig.Run( 1, 0 );
		check.Equal( null, rig.Wire( from, "Out", look, "A" ), "a position wires into Look At A" );
		rig.Run( 1, 0 );
		check.Equal( null, rig.Wire( to, "Out", look, "B" ), "a position wires into Look At B" );
		rig.Run( 1, 0 );
		look.RunEvaluate();
		Expect( check, look, "Found", CircuitValue.Of( true ) );
		Expect( check, look, "Distance", Number( 100 ) );
		check.Near( 90, look.Output( "Angle" ).Angle.yaw, 0.01f, "gate.look_at Angle points from A to B" );
	}

	static void PlayerFilter( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		var filter = Spawn( rig, covered, "player_filter" );
		var prop = rig.Object( "circuit_test_player_filter_nonplayer" );
		foreach ( var entity in new GameObject[] { null, prop } )
		{
			Drive( check, filter, "Player AllowList BlockList", new[]
			{
				CircuitValue.Of( entity ), Text( "76561198000000001" ), Text( "" )
			} );
			Expect( check, filter, "Allowed", CircuitValue.Of( false ) );
			Expect( check, filter, "Blocked", CircuitValue.Of( false ) );
		}
	}

	static void Numeric( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		Binary( check, rig, covered, "add", 2, 3, 5 );
		Binary( check, rig, covered, "subtract", 2, 3, -1 );
		Binary( check, rig, covered, "multiply", -4, 2.5, -10 );
		Binary( check, rig, covered, "divide", 7, 2, 3.5 );
		Binary( check, rig, covered, "divide", 7, 0, 0 );
		Binary( check, rig, covered, "modulo", -1, 3, 2 );
		Binary( check, rig, covered, "modulo", 7, 0, 0 );
		Binary( check, rig, covered, "power", 2, 10, 1024 );
		Binary( check, rig, covered, "power", -8, 0.5, 0 );
		Binary( check, rig, covered, "power", 1e300, 2, 0 );
		Binary( check, rig, covered, "min", 4, -2, -2 );
		Binary( check, rig, covered, "max", 4, -2, 4 );
		Unary( check, rig, covered, "negate", 3, -3 );
		Unary( check, rig, covered, "abs", -3.5, 3.5 );
		Unary( check, rig, covered, "floor", -1.5, -2 );
		Unary( check, rig, covered, "ceil", 1.2, 2 );
		Unary( check, rig, covered, "round", -2.5, -3 );
		Unary( check, rig, covered, "sqrt", 16, 4 );
		Unary( check, rig, covered, "sqrt", -4, 0 );
		var clamp = Spawn( rig, covered, "clamp" );
		Drive( check, clamp, "Min Max Value", new[] { Number( 1 ), Number( 9 ), Number( 15 ) } );
		Expect( check, clamp, "Out", Number( 9 ) );

		Unary( check, rig, covered, "sin", 30, 0.5 );
		Unary( check, rig, covered, "cos", 60, 0.5 );
		Unary( check, rig, covered, "tan", 45, 1 );
		Unary( check, rig, covered, "asin", 0.5, 30 );
		Unary( check, rig, covered, "acos", 0.5, 60 );
		Unary( check, rig, covered, "atan", 1, 45 );
		Binary( check, rig, covered, "atan2", 1, -1, 135 );
	}

	static void Logic( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		Compare( check, rig, covered, "equal", false, true, false );
		Compare( check, rig, covered, "not_equal", true, false, true );
		Compare( check, rig, covered, "less", true, false, false );
		Compare( check, rig, covered, "less_equal", true, true, false );
		Compare( check, rig, covered, "greater", false, false, true );
		Compare( check, rig, covered, "greater_equal", false, true, true );
		Truth( check, rig, covered, "and", false, false, false, true );
		Truth( check, rig, covered, "or", false, true, true, true );
		Truth( check, rig, covered, "xor", false, true, true, false );
		Truth( check, rig, covered, "nand", true, true, true, false );
		Truth( check, rig, covered, "nor", true, false, false, false );
		Truth( check, rig, covered, "xnor", true, false, false, true );
		var not = Spawn( rig, covered, "not" );
		Drive( check, not, "A", new[] { CircuitValue.Of( false ) } );
		Expect( check, not, "Out", CircuitValue.Of( true ) );
		Drive( check, not, "A", new[] { CircuitValue.Of( true ) } );
		Expect( check, not, "Out", CircuitValue.Of( false ) );

		var choose = Spawn( rig, covered, "if" );
		Drive( check, choose, "Then Else Condition", new[] { Number( 2 ), Number( 9 ), CircuitValue.Of( true ) } );
		Expect( check, choose, "Out", Number( 2 ) );
		Drive( check, choose, "Condition", new[] { CircuitValue.Of( false ) } );
		Expect( check, choose, "Out", Number( 9 ) );
		var select = Spawn( rig, covered, "select" );
		Drive( check, select, "A B C D Index", new[] { Number( 10 ), Number( 20 ), Number( 30 ), Number( 40 ), Number( 1.6 ) } );
		Expect( check, select, "Out", Number( 20 ) );
		Drive( check, select, "Index", new[] { Number( 5 ) } );
		Expect( check, select, "Out", Number( 0 ) );
	}

	static void Stateful( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		var latch = Spawn( rig, covered, "latch" );
		Drive( check, latch, "Data Store", new[] { Number( 7 ), CircuitValue.Of( true ) } );
		Drive( check, latch, "Data", new[] { Number( 9 ) } );
		Expect( check, latch, "Out", Number( 7 ) );
		Drive( check, latch, "Reset", new[] { CircuitValue.Of( true ) } );
		Expect( check, latch, "Out", Number( 0 ) );

		var toggle = Spawn( rig, covered, "toggle" );
		Drive( check, toggle, "In", new[] { CircuitValue.Of( true ) } );
		toggle.RunEvaluate();
		Expect( check, toggle, "Out", CircuitValue.Of( true ) );
		Drive( check, toggle, "In", new[] { CircuitValue.Of( false ) } );
		Drive( check, toggle, "In", new[] { CircuitValue.Of( true ) } );
		Expect( check, toggle, "Out", CircuitValue.Of( false ) );

		var counter = Spawn( rig, covered, "counter" );
		Drive( check, counter, "Increment", new[] { CircuitValue.Of( true ) } );
		counter.RunEvaluate();
		Expect( check, counter, "Count", Number( 1 ) );
		Drive( check, counter, "Increment Reset", new[] { CircuitValue.Of( false ), CircuitValue.Of( true ) } );
		Drive( check, counter, "Increment", new[] { CircuitValue.Of( true ) } );
		Expect( check, counter, "Count", Number( 0 ) );

		var timer = Spawn( rig, covered, "timer" );
		Drive( check, timer, "Run", new[] { CircuitValue.Of( true ) } );
		timer.RunThink( 0.25f );
		Drive( check, timer, "Run", new[] { CircuitValue.Of( false ) } );
		timer.RunThink( 0.25f );
		Expect( check, timer, "Elapsed", Number( 0.25 ) );

		var pulse = (CircuitPulseGate)Spawn( rig, covered, "pulse" );
		pulse.Interval = 0.02f;
		Drive( check, pulse, "Run", new[] { CircuitValue.Of( true ) } );
		pulse.RunThink( 0.02f );
		Expect( check, pulse, "Out", CircuitValue.Of( false ) );
		pulse.RunThink( 0.02f );
		Expect( check, pulse, "Out", CircuitValue.Of( true ) );
		pulse.RunThink( 0.02f );
		Expect( check, pulse, "Out", CircuitValue.Of( false ) );
		check.Equal( 25, (int)Math.Round( pulse.EffectiveHz ), "20 ms request at 50 ticks/s reports 25 Hz" );
		Drive( check, pulse, "Run", new[] { CircuitValue.Of( false ) } );
		pulse.RunThink( 0.02f );
		Drive( check, pulse, "Run", new[] { CircuitValue.Of( true ) } );
		pulse.RunThink( 0.02f );
		Expect( check, pulse, "Out", CircuitValue.Of( false ) );
		pulse.RunThink( 0.02f );
		Expect( check, pulse, "Out", CircuitValue.Of( true ) );

		var delay = (CircuitDelayGate)Spawn( rig, covered, "delay" );
		delay.Seconds = 0.25f;
		Drive( check, delay, "In", new[] { Number( 7 ) } );
		delay.RunThink( 0.125f );
		Expect( check, delay, "Out", Number( 0 ) );
		delay.RunThink( 0.125f );
		Expect( check, delay, "Out", Number( 7 ) );
		CheckDelayQueue( check, delay );
	}

	static void CheckDelayQueue( CircuitCheck check, CircuitDelayGate delay )
	{
		delay.Seconds = 1f;
		Drive( check, delay, "In", new[] { Number( 8 ) } );
		delay.RunThink( 0.125f );
		Drive( check, delay, "In", new[] { Number( 9 ) } );
		delay.RunThink( 0.125f );
		for ( var value = 10; value < 1033; value++ )
		{
			delay.Accept( "In", Number( value ) );
			delay.RunEvaluate();
		}
		check.Equal( 1024, delay.Pending, "delay bounds the pending queue" );
		delay.Seconds = 0f;
		delay.RunThink( 0.75f );
		Expect( check, delay, "Out", Number( 7 ) );
		delay.RunThink( 0.125f );
		Expect( check, delay, "Out", Number( 9 ) );
		delay.RunThink( 0.125f );
		Expect( check, delay, "Out", Number( 1032 ) );
		check.Equal( 0, delay.Pending, "all surviving changes drain" );
		Drive( check, delay, "In", new[] { Number( 1033 ) } );
		Expect( check, delay, "Out", Number( 1033 ) );
	}

	static void Vectors( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		var x = CircuitValue.Of( new Vector3( 1, 0, 0 ) );
		var y = CircuitValue.Of( new Vector3( 0, 1, 0 ) );
		var zero = CircuitValue.Of( Vector3.Zero );
		Case( check, rig, covered, "vector_compose", "X Y Z", CircuitValue.Of( new Vector3( 1, 2, 3 ) ), new[] { Number( 1 ), Number( 2 ), Number( 3 ) } );
		var split = Spawn( rig, covered, "vector_split" );
		Drive( check, split, "In", new[] { CircuitValue.Of( new Vector3( 3, -2, 1 ) ) } );
		Expect( check, split, "X", Number( 3 ) );
		Expect( check, split, "Y", Number( -2 ) );
		Expect( check, split, "Z", Number( 1 ) );
		Case( check, rig, covered, "vector_add", "A B", CircuitValue.Of( new Vector3( 1, 1, 0 ) ), new[] { x, y } );
		Case( check, rig, covered, "vector_subtract", "A B", CircuitValue.Of( new Vector3( 1, -1, 0 ) ), new[] { x, y } );
		Case( check, rig, covered, "vector_scale", "Vector Scale", CircuitValue.Of( new Vector3( 3, 0, 0 ) ), new[] { x, Number( 3 ) } );
		var diagonal = CircuitValue.Of( new Vector3( 0, 3, 4 ) );
		Case( check, rig, covered, "vector_length", "A", Number( 5 ), new[] { diagonal } );
		Case( check, rig, covered, "vector_normalize", "A", zero, new[] { zero } );
		Case( check, rig, covered, "vector_dot", "A B", Number( 3 ), new[] { y, diagonal } );
		Case( check, rig, covered, "vector_cross", "A B", CircuitValue.Of( Vector3.Up ), new[] { x, y } );
		Case( check, rig, covered, "vector_distance", "A B", Number( 5 ), new[] { zero, diagonal } );
		var angles = CircuitValue.Of( new Angles( 10, -20, 30 ) );
		Case( check, rig, covered, "angle_compose", "Pitch Yaw Roll", angles, new[] { Number( 10 ), Number( -20 ), Number( 30 ) } );
		var splitAngle = Spawn( rig, covered, "angle_split" );
		Drive( check, splitAngle, "In", new[] { angles } );
		Expect( check, splitAngle, "Pitch", Number( 10 ) );
		Expect( check, splitAngle, "Yaw", Number( -20 ) );
		Expect( check, splitAngle, "Roll", Number( 30 ) );
	}

	static void Strings( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered )
	{
		Case( check, rig, covered, "string_concat", "A B", Text( "abcd" ), new[] { Text( "ab" ), Text( "cd" ) } );
		Case( check, rig, covered, "string_length", "A", Number( 4 ), new[] { Text( "abcd" ) } );
		Case( check, rig, covered, "string_upper", "A", Text( "ABC" ), new[] { Text( "aBc" ) } );
		Case( check, rig, covered, "string_lower", "A", Text( "abc" ), new[] { Text( "aBc" ) } );
		Case( check, rig, covered, "string_substring", "Text Start Length", Text( "bcd" ), new[] { Text( "abcdef" ), Number( 2 ), Number( 3 ) } );
		Case( check, rig, covered, "string_find", "Text Search", Number( 3 ), new[] { Text( "banana" ), Text( "nan" ) } );
		Case( check, rig, covered, "string_replace", "Text Find With", Text( "a+b+c" ), new[] { Text( "a-b-c" ), Text( "-" ), Text( "+" ) } );
		Case( check, rig, covered, "string_equal", "A B", CircuitValue.Of( false ), new[] { Text( "x" ), Text( "X" ) } );
		Case( check, rig, covered, "number_to_string", "A", Text( "3.14" ), new[] { Number( 3.14159 ) } );
		var parse = Spawn( rig, covered, "string_to_number" );
		Drive( check, parse, "A", new[] { Text( "-1.5" ) } );
		Expect( check, parse, "Out", Number( -1.5 ) );
		Expect( check, parse, "Valid", CircuitValue.Of( true ) );
		Drive( check, parse, "A", new[] { Text( "abc" ) } );
		Expect( check, parse, "Out", Number( 0 ) );
		Expect( check, parse, "Valid", CircuitValue.Of( false ) );
	}

	static CircuitValue Number( double value ) => CircuitValue.Of( value );
	static CircuitValue Text( string value ) => CircuitValue.Of( value );

	static void WiredGates( CircuitCheck check, CircuitTestRig rig )
	{
		var and = rig.Spawn( "gate.and" );
		var low = rig.Spawn( "gate.and" );
		var highA = rig.Spawn( "gate.not" );
		var highB = rig.Spawn( "gate.not" );
		Drive( check, highA, "A", new[] { CircuitValue.Of( false ) } );
		Drive( check, highB, "A", new[] { CircuitValue.Of( false ) } );
		check.Equal( null, rig.Wire( highA, "Out", and, "A" ), "a live true source claims A" );
		check.Equal( null, rig.Wire( highB, "Out", and, "B" ), "a live true source claims B" );
		rig.Run( 1, 0 );
		var wireA = and.WireInto( "A" );
		var wireB = and.WireInto( "B" );
		check.True( wireA?.Source == highA && wireB?.Source == highB, "both true inputs have live wires before expansion" );
		Expect( check, and, "Out", CircuitValue.Of( true ), "with two true wires" );
		check.Equal( null, rig.Wire( low, "Out", and, "C" ), "an actual false wire can claim the next AND input" );
		check.True( and.IsWired( "C" ), "false still counts as wired" );
		rig.Run( 1, 0 );
		Expect( check, and, "Out", CircuitValue.Of( false ), "with a third, false wire" );
		check.Equal( null, CircuitWiring.Unlink( Connection.Local, and, "C" ), "unlink the expansion input" );
		rig.Run( 1, 0 );
		check.True( !and.IsWired( "C" ), "the expansion input no longer has a wire" );
		check.True( and.WireInto( "A" ) == wireA && and.WireInto( "B" ) == wireB, "unlinking C preserves both original wires" );
		Expect( check, and, "Out", CircuitValue.Of( false ), "after unlinking the third" );

		var selector = rig.Spawn( "gate.if" );
		var text = rig.Spawn( "gate.string_upper" );
		Drive( check, text, "A", new[] { Text( "ready" ) } );
		check.Equal( null, rig.Wire( low, "Out", selector, "Condition" ), "control-first link is valid" );
		check.Equal( null, rig.Wire( text, "Out", selector, "Else" ), "a String data link after the Boolean control" );
		rig.Run( 1, 0 );
		Expect( check, selector, "Out", Text( "READY" ) );
		var bound = selector.WireInto( "Else" );
		var vector = rig.Spawn( "gate.vector_compose" );
		check.Equal( null, rig.Wire( vector, "Out", selector, "Else" ), "a Vector replaces String data" );
		rig.Run( 1, 0 );
		Expect( check, selector, "Out", CircuitValue.Of( Vector3.Zero ) );
		check.True( bound is not null && selector.WireInto( "Else" ) != bound, "with a new wire" );
	}

	static CircuitComponent Spawn( CircuitTestRig rig, HashSet<string> covered, string name )
	{
		var id = "gate." + name;
		covered.Add( id );
		return rig.Spawn( id );
	}

	static void Drive( CircuitCheck check, CircuitComponent gate, string ports, CircuitValue[] values )
	{
		var inputs = ports.Split( ' ' );
		for ( var index = 0; index < inputs.Length; index++ )
		{
			check.True( gate.Ports.FindInput( inputs[index] ) is not null, gate.CatalogId + " input " + inputs[index] );
			gate.Accept( inputs[index], values[index] );
		}
		gate.RunEvaluate();
	}

	static void Expect( CircuitCheck check, CircuitComponent gate, string port, CircuitValue expected, string when = "" )
	{
		var observed = gate.Output( port );
		var title = gate.CatalogId + " " + port + (when == "" ? "" : " " + when);
		check.True( observed is not null && observed.Type == expected.Type, title + " output type" );
		if ( observed is null || observed.Type != expected.Type ) return;
		if ( expected.Type == CircuitType.Number )
			check.True( double.IsFinite( observed.Number ) && Math.Abs( observed.Number - expected.Number ) <= 0.0001,
				$"{title}: expected {expected.Number}, got {observed.Number}" );
		else
			check.True( expected.Same( observed ), $"{title}: expected {expected}, got {observed}" );
	}

	static void Case( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered, string name, string ports, CircuitValue expected, CircuitValue[] values )
	{
		var gate = Spawn( rig, covered, name );
		Drive( check, gate, ports, values );
		Expect( check, gate, "Out", expected );
	}

	static void Unary( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered, string name, double a, double expected )
		=> Case( check, rig, covered, name, "A", Number( expected ), new[] { Number( a ) } );

	static void Binary( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered, string name, double a, double b, double expected )
		=> Case( check, rig, covered, name, "A B", Number( expected ), new[] { Number( a ), Number( b ) } );

	static void Compare( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered, string name, bool below, bool equal, bool above )
	{
		var gate = Spawn( rig, covered, name );
		var expected = new[] { below, equal, above };
		for ( var index = 0; index < expected.Length; index++ )
		{
			Drive( check, gate, "A B", new[] { Number( index + 1 ), Number( 2 ) } );
			Expect( check, gate, "Out", CircuitValue.Of( expected[index] ) );
		}
	}

	static void Truth( CircuitCheck check, CircuitTestRig rig, HashSet<string> covered, string name, bool neither, bool bOnly, bool aOnly, bool both )
	{
		var gate = Spawn( rig, covered, name );
		var expected = new[] { neither, bOnly, aOnly, both };
		for ( var index = 0; index < expected.Length; index++ )
		{
			Drive( check, gate, "A B", new[] { CircuitValue.Of( index >= 2 ), CircuitValue.Of( index % 2 != 0 ) } );
			Expect( check, gate, "Out", CircuitValue.Of( expected[index] ) );
		}
	}
}
