/// <summary>Gate settings as inputs, Toggle's Set and any-kind Equal. Item 103.</summary>
public static class CircuitGateSettingTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null ) return "requires solo host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Alike( check );
			Counter( check, rig );
			Timer( check, rig );
			Toggle( check, rig );
			Pulse( check, rig );
			Typed( check, rig );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void Alike( CircuitCheck check )
	{
		bool Same( CircuitValue a, CircuitValue b ) => CircuitCompareGate.Alike( a, b );
		var number = CircuitValue.Of( 5.0 );
		var zero = CircuitValue.Of( 0.0 );
		check.True( Same( number, CircuitValue.Of( 5.0 ) ) && !Same( number, zero ), "numbers as before" );
		check.True( Same( CircuitValue.Of( true ), CircuitValue.Of( 1.0 ) ), "on equals 1" );
		check.True( Same( CircuitValue.Of( "5" ), number ) && !Same( CircuitValue.Of( "five" ), zero ), "text only as the number it reads as" );
		check.True( Same( CircuitValue.Of( "a" ), CircuitValue.Of( "a" ) ) && !Same( CircuitValue.Of( "a" ), CircuitValue.Of( "b" ) ), "text" );
		check.True( Same( CircuitValue.Of( Vector3.One ), CircuitValue.Of( Vector3.One ) ) && !Same( CircuitValue.Of( Vector3.Zero ), zero ), "vectors" );
		check.True( !Same( CircuitValue.Of( (GameObject)null ), zero ), "nobody is not the number 0" );
	}

	static CircuitConstant Source( CircuitTestRig rig, float value )
	{
		var source = (CircuitConstant)rig.Spawn( "input.constant" );
		source.Value = value;
		CircuitSystem.Step( 0 );
		return source;
	}

	static void Set( CircuitConstant source, float value )
	{
		CircuitSystem.Step( 0 );
		source.Value = value;
		CircuitSystem.Step( 0 );
	}

	static void Counter( CircuitCheck check, CircuitTestRig rig )
	{
		var counter = (CircuitCounterGate)rig.Spawn( "gate.counter" );
		var up = Source( rig, 0 );
		var step = Source( rig, 3 );
		var limit = Source( rig, 4 );
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( up, "Out", counter, "Increment" ) is null, "Increment wire" );
		Set( up, 1 );
		check.Equal( 1.0, counter.Output( "Count" ).Number, "unwired settings count as before" );
		check.True( rig.Wire( step, "Out", counter, "Step" ) is null && rig.Wire( limit, "Out", counter, "Maximum" ) is null, "setting wires" );
		Set( up, 0 );
		Set( up, 1 );
		check.Equal( 4.0, counter.Output( "Count" ).Number, "wired step 3, held at the maximum 4" );
		Set( limit, 2 );
		check.Equal( 2.0, counter.Output( "Count" ).Number, "a lower maximum pulls the count down" );
		counter.Minimum = 1;
		var reset = Source( rig, 0 );
		check.True( rig.Wire( reset, "Out", counter, "Reset" ) is null, "Reset wire" );
		Set( reset, 1 );
		check.Equal( 1.0, counter.Output( "Count" ).Number, "reset stops at the minimum" );
	}

	static void Timer( CircuitCheck check, CircuitTestRig rig )
	{
		var timer = (CircuitTimerGate)rig.Spawn( "gate.timer" );
		var run = Source( rig, 1 );
		CircuitSystem.Step( 0 );
		rig.Wire( run, "Out", timer, "Run" );
		CircuitSystem.Step( 0 );
		rig.Run( 20, 0.1f );
		check.True( !timer.Output( "Done" ).IsOn, "no target, never done" );
		timer.Target = 3;
		rig.Run( 1, 0.1f );
		check.True( !timer.Output( "Done" ).IsOn, "before the target" );
		rig.Run( 10, 0.1f );
		check.True( timer.Output( "Done" ).IsOn && timer.Output( "Elapsed" ).Number > 3, "done, and still counting" );
	}

	static void Toggle( CircuitCheck check, CircuitTestRig rig )
	{
		var toggle = (CircuitToggleGate)rig.Spawn( "gate.toggle" );
		var on = Source( rig, 0 );
		var reset = Source( rig, 0 );
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( on, "Out", toggle, "Set" ) is null && rig.Wire( reset, "Out", toggle, "Reset" ) is null, "Toggle wires" );
		Set( on, 1 );
		check.True( toggle.Output( "Out" ).IsOn, "Set turns it on" );
		Set( on, 0 );
		check.True( toggle.Output( "Out" ).IsOn, "and it stays on" );
		Set( on, 1 );
		Set( reset, 1 );
		check.True( !toggle.Output( "Out" ).IsOn, "Reset wins over Set" );
	}

	static void Pulse( CircuitCheck check, CircuitTestRig rig )
	{
		var pulse = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
		var run = Source( rig, 1 );
		var interval = Source( rig, 0.5f );
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( run, "Out", pulse, "Run" ) is null && rig.Wire( interval, "Out", pulse, "Interval" ) is null, "Pulse wires" );
		CircuitSystem.Step( 0 );
		rig.Run( 2, 0.1f );
		check.Near( 2f, (float)pulse.EffectiveHz, 0.001f, "the wired interval" );
		check.Near( 1f, pulse.Interval, 0.001f, "the setting itself is left alone" );
	}

	static void Typed( CircuitCheck check, CircuitTestRig rig )
	{
		var times = (CircuitBinaryNumberGate)rig.Spawn( "gate.multiply" );
		times.BValue = "5";
		var source = Source( rig, 3 );
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( source, "Out", times, "A" ) is null, "A wire" );
		CircuitSystem.Step( 0 );
		check.Equal( 15.0, times.Output( "Out" ).Number, "a typed B" );
		var other = Source( rig, 2 );
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( other, "Out", times, "B" ) is null, "B wire" );
		CircuitSystem.Step( 0 );
		check.Equal( 6.0, times.Output( "Out" ).Number, "a wire wins over the typed value" );

		var clamp = (CircuitClampGate)rig.Spawn( "gate.clamp" );
		clamp.MaxValue = "10";
		var high = Source( rig, 25 );
		CircuitSystem.Step( 0 );
		rig.Wire( high, "Out", clamp, "Value" );
		CircuitSystem.Step( 0 );
		check.Equal( 10.0, clamp.Output( "Out" ).Number, "a typed Max" );
		clamp.MaxValue = "";
		CircuitSystem.Step( 0 );
		check.Equal( 0.0, clamp.Output( "Out" ).Number, "cleared, it is as before" );

		var join = (CircuitStringConcatGate)rig.Spawn( "gate.string_concat" );
		join.AValue = "go ";
		join.BValue = "on";
		CircuitSystem.Step( 0 );
		check.Equal( "go on", join.Output( "Out" ).Text, "typed text, no wires at all" );

		var equal = (CircuitEqualGate)rig.Spawn( "gate.equal" );
		equal.BValue = "admin";
		var word = Source( rig, 0 );
		word.Message = "admin";
		CircuitSystem.Step( 0 );
		rig.Wire( word, "Text", equal, "A" );
		CircuitSystem.Step( 0 );
		check.True( equal.Output( "Out" ).IsOn, "a typed word to compare with" );
	}
}
