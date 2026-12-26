/// <summary>
/// List, Random, Remap, Smooth, Look At, Sequencer and On Change: what each gives with one input wired, with its
/// settings wired, and at its edges. Unchanged inputs must keep the very same output values.
/// </summary>
public static class CircuitLogicPartTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Lists( check, rig );
			Randoms( check, rig );
			Remap( check, rig );
			Smooth( check, rig );
			LookAt( check, rig );
			Sequencer( check, rig );
			OnChange( check, rig );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static CircuitConstant Constant( CircuitTestRig rig, float value )
	{
		var constant = (CircuitConstant)rig.Spawn( "input.constant" );
		constant.Value = value;
		return constant;
	}

	static void Wire( CircuitCheck check, CircuitTestRig rig, CircuitComponent from, string output, CircuitComponent to, string input )
	{
		// A part evaluates only a few times a tick, so each wire starts a new one.
		CircuitSystem.Step( 0 );
		var reason = rig.Wire( from, output, to, input );
		check.True( reason is null, $"{output} wires into {to.CatalogId} {input}: {reason}" );
	}

	static void Lists( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitListGate)rig.Spawn( "gate.list" );
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Count" ), "an empty list has no entries" );
		check.True( !gate.Output( "Item" ).IsOn && !gate.Output( "Nearest" ).IsOn && !gate.Output( "Random" ).IsOn, "and gives nothing" );

		rig.Feed( gate, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( 5.0 ), CircuitValue.Of( "two" ), CircuitValue.Of( 7.0 ) } ) );
		check.Equal( 3.0, CircuitTestRig.Number( gate, "Count" ), "counts" );
		check.Equal( 5.0, CircuitTestRig.Number( gate, "Item" ), "gives the first entry by itself" );
		gate.Index = 2;
		check.Equal( "two", CircuitTestRig.Text( gate, "Item" ), "an entry keeps its kind" );
		var index = Constant( rig, 3 );
		Wire( check, rig, index, "Out", gate, "Index" );
		check.Equal( 7.0, CircuitTestRig.Number( gate, "Item" ), "a wired Index replaces the setting" );
		index.Value = 4;
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Item" ), "no such entry gives 0" );
		check.True( gate.Input( "List" ).Items.Any( x => x.Same( gate.Output( "Random" ) ) ), "Random gives an entry without Roll" );

		check.True( !CircuitTestRig.Bool( gate, "Contains" ), "nothing is looked for until Value is wired" );
		var value = Constant( rig, 7 );
		Wire( check, rig, value, "Out", gate, "Value" );
		check.True( CircuitTestRig.Bool( gate, "Contains" ) && CircuitTestRig.Number( gate, "Place" ) == 3, "finds Value and its place" );
		value.Value = 8;
		check.True( !CircuitTestRig.Bool( gate, "Contains" ) && CircuitTestRig.Number( gate, "Place" ) == 0, "and says when it isn't there" );

		var far = rig.Object( "far", new Vector3( 500, 0, 0 ) );
		var near = rig.Object( "near", new Vector3( 100, 0, 0 ) );
		rig.Feed( gate, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( far ), CircuitValue.Of( near ) } ) );
		rig.Run( 1, 0.05f );
		check.True( gate.Output( "Nearest" ).Entity == near, "the nearest to itself" );
		check.Near( 100, (float)CircuitTestRig.Number( gate, "Distance" ), 0.01f, "and how far" );
		var held = gate.Output( "Distance" );
		rig.Run( 3, 0.05f );
		check.True( gate.Output( "Distance" ) == held, "nothing new is made while nothing moves" );
		far.WorldPosition = new Vector3( 50, 0, 0 );
		rig.Run( 1, 0.05f );
		check.True( gate.Output( "Nearest" ).Entity == far, "follows what moves" );

		// The pick stays while it is in the list.
		var picked = gate.Output( "Random" ).Entity;
		rig.Feed( gate, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( near ), CircuitValue.Of( far ), CircuitValue.Of( 1.0 ) } ) );
		check.True( gate.Output( "Random" ).Entity == picked, "a changed list keeps the pick" );
		rig.Feed( gate, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( 9.0 ) } ) );
		check.Equal( 9.0, CircuitTestRig.Number( gate, "Random" ), "a pick that left is replaced" );

		var items = new List<CircuitValue>();
		for ( var i = 0; i < 100; i++ ) items.Add( CircuitValue.Of( (double)i ) );
		rig.Feed( gate, "List", CircuitValue.ArrayOf( items ) );
		var seen = new HashSet<double>();
		for ( var i = 0; i < 20; i++ )
		{
			rig.Feed( gate, "Roll", true );
			seen.Add( CircuitTestRig.Number( gate, "Random" ) );
			rig.Feed( gate, "Roll", false );
		}
		check.True( seen.Count > 5, "Roll picks again" );
	}

	static void Randoms( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitRandomGate)rig.Spawn( "gate.random" );
		var first = CircuitTestRig.Number( gate );
		check.True( first >= 0 && first <= 100 && first == Math.Floor( first ), "a number is there from the start" );
		rig.Run( 3, 0.05f );
		check.Equal( first, CircuitTestRig.Number( gate ), "and stays without Trigger" );

		gate.Min = 10;
		gate.Max = 12;
		var seen = new HashSet<double>();
		for ( var i = 0; i < 60; i++ )
		{
			rig.Feed( gate, "Trigger", true );
			seen.Add( CircuitTestRig.Number( gate ) );
			rig.Feed( gate, "Trigger", false );
		}
		check.True( seen.Count == 3 && seen.All( x => x == 10 || x == 11 || x == 12 ), "whole numbers, both ends included" );

		rig.Feed( gate, "Trigger", true );
		var held = CircuitTestRig.Number( gate );
		rig.Run( 3, 0.05f );
		check.Equal( held, CircuitTestRig.Number( gate ), "a held Trigger gives one number" );
		rig.Feed( gate, "Trigger", false );

		gate.Whole = false;
		gate.Min = 1;
		gate.Max = 0;
		var fraction = false;
		for ( var i = 0; i < 10; i++ )
		{
			rig.Feed( gate, "Trigger", true );
			var now = CircuitTestRig.Number( gate );
			check.True( now >= 0 && now <= 1, "swapped ends still make a range" );
			if ( now != Math.Floor( now ) ) fraction = true;
			rig.Feed( gate, "Trigger", false );
		}
		check.True( fraction, "fractions with Whole off" );

		Wire( check, rig, Constant( rig, 50 ), "Out", gate, "Min" );
		Wire( check, rig, Constant( rig, 60 ), "Out", gate, "Max" );
		check.True( CircuitTestRig.Number( gate ) >= 50 && CircuitTestRig.Number( gate ) <= 60, "a wired range counts at once" );
	}

	static void Remap( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitRemapGate)rig.Spawn( "gate.remap" );
		rig.Feed( gate, "In", 25.0 );
		check.Equal( 0.25, CircuitTestRig.Number( gate ), "0 to 100 becomes 0 to 1 by itself" );
		rig.Feed( gate, "In", 150.0 );
		check.Equal( 1.0, CircuitTestRig.Number( gate ), "clamped" );
		gate.Clamp = false;
		check.Equal( 1.5, CircuitTestRig.Number( gate ), "or not" );
		gate.OutMin = 10;
		gate.OutMax = -10;
		rig.Feed( gate, "In", 100.0 );
		check.Equal( -10.0, CircuitTestRig.Number( gate ), "a range may run backwards, and its end is exact" );
		gate.InMin = 100;
		check.Equal( -10.0, CircuitTestRig.Number( gate ), "a range without width is a step: on it" );
		rig.Feed( gate, "In", 99.0 );
		check.Equal( 10.0, CircuitTestRig.Number( gate ), "and below it" );
		gate.InMin = 0;
		Wire( check, rig, Constant( rig, 200 ), "Out", gate, "InMax" );
		rig.Feed( gate, "In", 100.0 );
		check.Equal( 0.0, CircuitTestRig.Number( gate ), "a wired setting replaces it" );
	}

	static void Smooth( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitSmoothGate)rig.Spawn( "gate.smooth" );
		rig.Feed( gate, "In", true );
		check.True( !CircuitTestRig.Bool( gate, "Arrived" ), "on its way" );
		rig.Run( 5, 0.1f );
		check.Near( 0.5f, (float)CircuitTestRig.Number( gate ), 0.001f, "on and off fade at Speed" );
		rig.Run( 6, 0.1f );
		check.Equal( 1.0, CircuitTestRig.Number( gate ), "and end exactly" );
		check.True( CircuitTestRig.Bool( gate, "Arrived" ), "arrived" );
		var held = gate.Output( "Out" );
		rig.Run( 3, 0.1f );
		check.True( gate.Output( "Out" ) == held, "nothing new is made at rest" );

		var speed = Constant( rig, 10 );
		Wire( check, rig, speed, "Out", gate, "Speed" );
		rig.Feed( gate, "In", new Vector3( 5, 0, 0 ) );
		check.Near( new Vector3( 5, 0, 0 ), CircuitTestRig.Vector( gate ), 0.001f, "a new kind starts where it is" );
		rig.Feed( gate, "In", new Vector3( 5, 30, 0 ) );
		rig.Run( 10, 0.1f );
		check.Near( new Vector3( 5, 10, 0 ), CircuitTestRig.Vector( gate ), 0.01f, "a position moves at the wired Speed" );

		rig.Feed( gate, "In", new Angles( 0, 170, 0 ) );
		rig.Feed( gate, "In", new Angles( 0, -170, 0 ) );
		rig.Run( 10, 0.1f );
		check.Near( 180, MathF.Abs( gate.Output( "Out" ).Angle.yaw ), 0.1f, "an angle takes the short way round" );
		rig.Run( 11, 0.1f );
		check.Near( -170, gate.Output( "Out" ).Angle.yaw, 0.001f, "and ends exactly" );

		var target = rig.Object( "followed", new Vector3( 100, 0, 0 ) );
		rig.Feed( gate, "In", CircuitValue.Of( target ) );
		rig.Run( 1, 0.1f );
		check.Near( new Vector3( 100, 0, 0 ), CircuitTestRig.Vector( gate ), 0.01f, "an object is followed as a position" );
		target.WorldPosition = new Vector3( 100, 0, 50 );
		rig.Run( 10, 0.1f );
		check.Near( new Vector3( 100, 0, 10 ), CircuitTestRig.Vector( gate ), 0.05f, "also when it moves without a new value" );
	}

	static void LookAt( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitLookAtGate)rig.Spawn( "gate.look_at", new Vector3( 0, 0, 0 ) );
		check.True( !CircuitTestRig.Bool( gate, "Found" ), "nothing to look at" );

		var place = rig.Spawn( "gate.vector_compose" );
		rig.Feed( place, "Y", 100.0 );
		Wire( check, rig, place, "Out", gate, "B" );
		check.True( CircuitTestRig.Bool( gate, "Found" ), "B alone looks from the part itself" );
		check.Near( 90, gate.Output( "Angle" ).Angle.yaw, 0.01f, "towards B" );
		check.Near( new Vector3( 0, 1, 0 ), CircuitTestRig.Vector( gate, "Direction" ), 0.001f, "also as a direction" );
		check.Near( 100, (float)CircuitTestRig.Number( gate, "Distance" ), 0.01f, "and how far" );
		var held = gate.Output( "Angle" );
		rig.Run( 3, 0.05f );
		check.True( gate.Output( "Angle" ) == held, "nothing new is made while nothing moves" );
		gate.GameObject.WorldPosition = new Vector3( 100, 100, 0 );
		rig.Run( 1, 0.05f );
		check.Near( 180, MathF.Abs( gate.Output( "Angle" ).Angle.yaw ), 0.01f, "the part itself may move" );

		var start = rig.Spawn( "gate.vector_compose" );
		rig.Feed( start, "Y", 100.0 );
		rig.Feed( start, "Z", 100.0 );
		Wire( check, rig, start, "Out", gate, "A" );
		check.Near( 90, gate.Output( "Angle" ).Angle.pitch, 0.01f, "from A straight down to B" );
		rig.Feed( place, "X", 100.0 );
		gate.Flat = true;
		check.Near( 0, gate.Output( "Angle" ).Angle.pitch, 0.01f, "Flat does not look down" );
		check.Near( 0, gate.Output( "Angle" ).Angle.yaw, 0.01f, "it only turns" );

		// An object that goes away leaves the angle and says so.
		var list = rig.Spawn( "gate.list" );
		var target = rig.Object( "looked at", new Vector3( 0, -500, 100 ) );
		rig.Feed( list, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( target ) } ) );
		var seer = (CircuitLookAtGate)rig.Spawn( "gate.look_at", new Vector3( 0, 0, 100 ) );
		Wire( check, rig, list, "Item", seer, "B" );
		rig.Run( 2, 0.05f );
		check.Near( -90, seer.Output( "Angle" ).Angle.yaw, 0.01f, "looks at an object" );
		rig.Feed( list, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( (GameObject)null ) } ) );
		rig.Run( 2, 0.05f );
		check.True( !CircuitTestRig.Bool( seer, "Found" ), "Found goes off when it is gone" );
		check.Near( -90, seer.Output( "Angle" ).Angle.yaw, 0.01f, "and the angle stays" );

		// A prop is looked at by its centre, also after it turned, and a player by the eyes.
		var prop = rig.Object( "off centre", new Vector3( 200, 0, 100 ) );
		var box = prop.AddComponent<BoxCollider>();
		box.Center = new Vector3( 0, 0, 200 );
		box.Scale = new Vector3( 10, 10, 10 );
		rig.Feed( list, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( prop ) } ) );
		rig.Run( 2, 0.05f );
		check.Near( -45, seer.Output( "Angle" ).Angle.pitch, 0.1f, "looks at the centre of an object" );
		prop.WorldRotation = Rotation.From( 180, 0, 0 );
		rig.Run( 2, 0.05f );
		check.Near( 45, seer.Output( "Angle" ).Angle.pitch, 0.1f, "and the centre turns with it" );

		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "a local player to look at" );
		if ( !player.IsValid() ) return;
		var limits = CircuitHost.Limits();
		var hidden = limits.AllowHiddenPlayers;
		try
		{
			limits.AllowHiddenPlayers = true;
			rig.Feed( list, "List", CircuitValue.ArrayOf( new[] { CircuitValue.Of( player.GameObject ) } ) );
			rig.Run( 2, 0.05f );
			var way = (player.EyeTransform.Position - seer.WorldPosition).Normal;
			check.Near( way, CircuitTestRig.Vector( seer, "Direction" ), 0.001f, "looks a player in the eyes" );
		}
		finally
		{
			limits.AllowHiddenPlayers = hidden;
		}
	}

	static int Lit( CircuitComponent gate )
	{
		var lit = 0;
		for ( var i = 1; i <= CircuitSequencerGate.MaxSteps; i++ )
			if ( CircuitTestRig.Bool( gate, "Out" + i ) ) lit = lit == 0 ? i : -1;
		return lit;
	}

	static void Press( CircuitTestRig rig, CircuitComponent gate, string input )
	{
		rig.Feed( gate, input, true );
		rig.Feed( gate, input, false );
	}

	static void Sequencer( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitSequencerGate)rig.Spawn( "gate.sequencer" );
		check.Equal( 0, Lit( gate ), "everything starts off" );
		for ( var i = 1; i <= 4; i++ )
		{
			Press( rig, gate, "Next" );
			check.Equal( i, Lit( gate ), "Next goes one step on" );
			check.Equal( (double)i, CircuitTestRig.Number( gate, "Step" ), "and Step says which" );
		}
		Press( rig, gate, "Next" );
		check.Equal( 1, Lit( gate ), "Loop begins again" );
		rig.Run( 20, 0.1f );
		check.Equal( 1, Lit( gate ), "without Run time does nothing" );
		Press( rig, gate, "Reset" );
		check.Equal( 0, Lit( gate ), "Reset turns everything off" );

		gate.Seconds = 0.5f;
		gate.Steps = 2;
		gate.Loop = false;
		rig.Feed( gate, "Run", true );
		check.Equal( 1, Lit( gate ), "Run shows the first step at once" );
		rig.Run( 4, 0.1f );
		check.Equal( 1, Lit( gate ), "for its whole time" );
		rig.Run( 1, 0.1f );
		check.Equal( 2, Lit( gate ), "then the second" );
		rig.Run( 5, 0.1f );
		check.True( Lit( gate ) == 0 && CircuitTestRig.Bool( gate, "Done" ), "without Loop it ends, off and Done" );
		rig.Run( 10, 0.1f );
		Press( rig, gate, "Next" );
		check.True( Lit( gate ) == 0 && CircuitTestRig.Bool( gate, "Done" ), "and stays ended" );
		rig.Feed( gate, "Reset", true );
		check.True( !CircuitTestRig.Bool( gate, "Done" ) && Lit( gate ) == 0, "until Reset" );
		rig.Feed( gate, "Reset", false );
		check.Equal( 1, Lit( gate ), "which starts it over while Run is on" );
		rig.Feed( gate, "Run", false );
		rig.Run( 10, 0.1f );
		check.Equal( 1, Lit( gate ), "Run off holds the step" );

		Wire( check, rig, Constant( rig, 8 ), "Out", gate, "Steps" );
		for ( var i = 0; i < 7; i++ ) Press( rig, gate, "Next" );
		check.Equal( 8, Lit( gate ), "a wired Steps replaces the setting" );
	}

	static void OnChange( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitOnChangeGate)rig.Spawn( "gate.on_change" );
		gate.Seconds = 0.2f;
		rig.Run( 1, 0.1f );
		check.True( !CircuitTestRig.Bool( gate, "Changed" ), "quiet at the start" );
		rig.Feed( gate, "In", 5.0 );
		check.True( CircuitTestRig.Bool( gate, "Changed" ), "a change pulses at once" );
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Previous" ), "Previous is the value before" );
		rig.Run( 2, 0.1f );
		check.True( CircuitTestRig.Bool( gate, "Changed" ), "the pulse lasts its time" );
		rig.Run( 1, 0.1f );
		check.True( !CircuitTestRig.Bool( gate, "Changed" ), "and ends" );

		rig.Feed( gate, "In", "text" );
		check.True( CircuitTestRig.Bool( gate, "Changed" ) && CircuitTestRig.Number( gate, "Previous" ) == 5, "any kind counts" );
		rig.Feed( gate, "In", new Vector3( 1, 2, 3 ) );
		check.Equal( "text", CircuitTestRig.Text( gate, "Previous" ), "Previous keeps its kind" );
		var edges = 0;
		var was = true;
		for ( var i = 0; i < 10; i++ )
		{
			CircuitSystem.Step( 0.1f );
			var on = CircuitTestRig.Bool( gate, "Changed" );
			if ( on && !was ) edges++;
			was = on;
		}
		check.True( edges == 1 && !was, $"a change during a pulse gives one more: {edges}" );

		var constant = Constant( rig, 42 );
		Wire( check, rig, constant, "Out", gate, "In" );
		rig.Run( 1, 0.1f );
		check.True( !CircuitTestRig.Bool( gate, "Changed" ), "wiring something in is no change" );
		constant.Value = 43;
		check.True( CircuitTestRig.Bool( gate, "Changed" ) && CircuitTestRig.Number( gate, "Previous" ) == 42, "what it does afterwards is" );
		gate.Seconds = 0;
		rig.Run( 5, 0.1f );
		constant.Value = 44;
		check.True( CircuitTestRig.Bool( gate, "Changed" ), "the shortest pulse comes on" );
		rig.Run( 2, 0.1f );
		check.True( !CircuitTestRig.Bool( gate, "Changed" ), "for a tick" );
	}
}
