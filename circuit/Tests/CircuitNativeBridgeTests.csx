/// <summary>
/// Circuit's Number and Bool ports are real Sandbox signal ports: a Circuit output drives a stock
/// Sandbox input (a point light), a stock output (a button) drives a Circuit input, and native
/// wires carry exact numbers between Circuit components too.
/// </summary>
public static class CircuitNativeBridgeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			// Circuit Bool output → stock PointLightEntity.On.
			var not = (CircuitNotGate)rig.Spawn( "gate.not" );
			var light = rig.Object( "circuit_test_light" ).AddComponent<PointLightEntity>();
			light.On = false;
			not.Out.Connections.Add( new SignalConnection { Target = light, Input = "On" } );
			CircuitSystem.Step( 0 );
			check.True( light.On, "NOT's on output turns the light on (re-sent each tick)" );
			rig.Feed( not, "A", true );
			check.True( !light.On, "NOT going off turns the light off at once" );
			rig.Feed( not, "A", false );
			check.True( light.On, "and on again" );

			// Circuit Number output → a Circuit native input over a stock signal wire, exact value.
			var add = (CircuitAddGate)rig.Spawn( "gate.add" );
			var negate = rig.Spawn( "gate.negate" );
			add.Out.Connections.Add( new SignalConnection { Target = negate, Input = "A" } );
			rig.Feed( add, "A", 2.25 );
			check.Equal( 2.25, negate.Input( "A" ).Number, "a native wire carries the exact number" );
			check.Equal( -2.25, CircuitTestRig.Number( negate ), "and the target evaluates" );

			// Stock ButtonEntity.Pressed → Circuit AND input.
			var and = rig.Spawn( "gate.and" );
			rig.Feed( and, "B", true );
			var button = rig.Object( "circuit_test_button" ).AddComponent<ButtonEntity>();
			button.Pressed.Connections.Add( new SignalConnection { Target = and, Input = "A" } );
			button.Pressed.Emit( button, true );
			check.True( and.Input( "A" ).IsOn, "the button press reaches the Circuit input" );
			check.True( CircuitTestRig.Bool( and ), "and AND turns on" );
			button.Pressed.Emit( button, false );
			check.True( !CircuitTestRig.Bool( and ), "release turns AND off" );

			// Stock signal straight into a native property also works for numbers.
			var direct = (CircuitBinaryNumberGate)rig.Spawn( "gate.multiply" );
			direct.A = 3;
			direct.B = 4;
			check.Equal( 12.0, CircuitTestRig.Number( direct ), "setting native properties evaluates" );
			check.Near( 3f, direct.A, 0.0001f, "native property reads the input" );

			// Native outputs carry on re-sending each tick (for inputs that need a steady signal).
			light.On = false;
			CircuitSystem.Step( 0 );
			check.True( light.On, "an unchanged on output is sent again next tick" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
