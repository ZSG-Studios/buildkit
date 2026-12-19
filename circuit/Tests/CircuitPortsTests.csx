/// <summary>
/// CircuitPorts and CircuitPort: declaring, finding and default values; component port access.
/// </summary>
public static class CircuitPortsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();

		var ports = new CircuitPorts();
		var a = ports.Input( "A", CircuitType.Number );
		ports.Input( "Name", CircuitType.String );
		var output = ports.Output( "Out", CircuitType.Bool );

		check.Equal( 2, ports.Inputs.Count, "two inputs" );
		check.Equal( 1, ports.Outputs.Count, "one output" );
		check.True( ports.FindInput( "a" ) == a, "inputs are found ignoring case" );
		check.True( ports.FindOutput( "OUT" ) == output, "outputs are found ignoring case" );
		check.True( ports.FindInput( "Out" ) is null, "an output isn't an input" );
		check.True( ports.FindInput( null ) is null, "no id finds nothing" );
		check.True( a.IsInput && !output.IsInput, "direction kept" );
		check.True( a.Value.Same( CircuitValue.Default( CircuitType.Number ) ), "inputs start at their default" );
		check.Equal( CircuitType.String, ports.Inputs[1].Value.Type, "string input starts as a string" );
		check.True( !output.Native, "no native mirror unless asked" );
		check.True( a.Label.StartsWith( "A (" ), "label names the port and its kind" );

		var rig = new CircuitTestRig();
		try
		{
			var gate = rig.Spawn( "gate.add" );
			check.Equal( 2, gate.Ports.Inputs.Count, "add has two inputs" );
			check.True( gate.Ports.FindOutput( "Out" )?.Native == true, "add's Number output is mirrored natively" );
			check.True( gate.Input( "A" ) is not null && gate.Input( "Zzz" ) is null, "Input finds only real inputs" );
			check.True( gate.Output( "Out" ) is not null && gate.Output( "A" ) is null, "Output finds only real outputs" );
			check.True( gate.Accept( "A", CircuitValue.Of( 2.0 ) ), "accepting a new value reports a change" );
			check.True( !gate.Accept( "A", CircuitValue.Of( 2.0 ) ), "accepting the same value reports no change" );
			check.True( !gate.Accept( "Nope", CircuitValue.Of( 2.0 ) ), "accepting into a missing input does nothing" );
			check.True( gate.Accept( "B", CircuitValue.Of( true ) ), "a Bool converts into a Number input" );
			check.Equal( CircuitType.Number, gate.Input( "B" ).Type, "the input keeps its kind" );
			check.True( gate.Describe().Contains( "A = 2" ) && gate.Describe().Contains( "→" ), "describe lists inputs and outputs" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
