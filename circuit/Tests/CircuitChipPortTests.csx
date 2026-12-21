/// <summary>
/// Chip ports: @inputs/@outputs become typed Circuit ports, Number/Bool ones also native signal
/// slots; wired values reach the program and its outputs reach other components; a new program
/// re-declares the ports, clearing both directions on layout changes;
/// @trigger, ~Input, ->Port and $Delta behave like Expression 2.
/// </summary>
public static class CircuitChipPortTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var chip = rig.Chip( "@inputs A B:vector On:bool\n@outputs Out Name:string Flag:bool\nOut = A * 2\nName = \"x\" + A\nFlag = On" );
			check.Equal( "", CircuitChipTestRig.Error( chip ), "the program runs" );
			check.Equal( "A:Number B:Vector On:Bool", string.Join( " ", chip.Ports.Inputs.Select( x => x.Id + ":" + x.Type ) ), "typed inputs" );
			check.Equal( "Out:Number Name:String Flag:Bool", string.Join( " ", chip.Ports.Outputs.Select( x => x.Id + ":" + x.Type ) ), "typed outputs" );

			// Wired in and out like any gate.
			var add = rig.Circuit.Spawn( "gate.add" );
			var after = rig.Circuit.Spawn( "gate.add" );
			check.Equal( null, rig.Circuit.Wire( add, "Out", chip, "A" ), "a gate wires into the chip" );
			check.Equal( null, rig.Circuit.Wire( chip, "Out", after, "A" ), "the chip wires into a gate" );
			rig.Circuit.Feed( add, "A", 3.0 );
			check.Equal( 6.0, CircuitTestRig.Number( chip, "Out" ), "the wired value runs the program" );
			check.Equal( 6.0, CircuitTestRig.Number( after ), "and its output travels on" );
			check.Equal( "x3", CircuitTestRig.Text( chip, "Name" ), "string output" );
			rig.Circuit.Feed( chip, "On", true );
			check.True( CircuitTestRig.Bool( chip, "Flag" ), "bool input and output" );

			// Native slots: In1 is the first Number/Bool input, Out1 the first Number/Bool output.
			chip.In1 = 5;
			check.Equal( 10.0, CircuitTestRig.Number( chip, "Out" ), "native In1 sets A" );
			var negate = rig.Circuit.Spawn( "gate.negate" );
			chip.Out1.Connections.Add( new SignalConnection { Target = negate, Input = "A" } );
			rig.Run( 1 );
			check.Equal( 10.0, negate.Input( "A" ).Number, "native Out1 carries Out" );

			// Remove the artificial native listener before testing direct host programming.
			chip.Out1.Connections.Clear();
			// New layout: even A and Out lose their wires.
			var name = rig.Circuit.Spawn( "gate.string_length" );
			check.Equal( null, rig.Circuit.Wire( chip, "Name", name, "A" ), "string output wired" );
			Program( chip, "@inputs A\n@outputs Out Name\nOut = A + 1" );
			check.Equal( "", CircuitChipTestRig.Error( chip ), "the new program runs" );
			check.Equal( "A:Number", string.Join( " ", chip.Ports.Inputs.Select( x => x.Id + ":" + x.Type ) ), "inputs re-declared" );
			check.Equal( "Out:Number Name:Number", string.Join( " ", chip.Ports.Outputs.Select( x => x.Id + ":" + x.Type ) ), "outputs re-declared" );
			check.Equal( 0, chip.Wires.Count, "the wire into A is cleared" );
			check.Equal( 0, after.Wires.Count, "the wire from Out is cleared" );
			check.Equal( 0, name.Wires.Count, "the wire from Name (now a number) is dropped" );
			rig.Circuit.Feed( add, "A", 4.0 );
			check.Equal( 0.0, after.Input( "A" ).Number, "the former destination stays reset" );

			Program( chip, "@inputs A:string\n@outputs Other" );
			check.Equal( 0, chip.Wires.Count, "a number wire into a string input is dropped" );
			check.Equal( 0, after.Wires.Count, "a wire from a removed output is dropped" );

			// @trigger: only listed inputs run the main body; ~ tells which input did.
			var trigger = rig.Chip( "@inputs A B\n@outputs Runs WasA\n@trigger A\nRuns++\nWasA = ~A" );
			rig.Circuit.Feed( trigger, "B", 1.0 );
			check.Equal( 1.0, CircuitTestRig.Number( trigger, "Runs" ), "B doesn't trigger (only the first run)" );
			rig.Circuit.Feed( trigger, "A", 1.0 );
			check.Equal( 2.0, CircuitTestRig.Number( trigger, "Runs" ), "A triggers" );
			check.Equal( 1.0, CircuitTestRig.Number( trigger, "WasA" ), "~A is true for A's run" );

			var none = rig.Chip( "@inputs A\n@outputs Runs\n@trigger none\nRuns++" );
			rig.Circuit.Feed( none, "A", 1.0 );
			check.Equal( 1.0, CircuitTestRig.Number( none, "Runs" ), "@trigger none" );

			// -> tells whether a port is wired; $ is the change since the last run.
			var probe = rig.Chip( "@inputs A B\n@outputs WiredA WiredB Delta\n@persist Last\nWiredA = ->A\nWiredB = ->B\nDelta = $A" );
			var source = rig.Circuit.Spawn( "gate.add" );
			rig.Circuit.Wire( source, "Out", probe, "A" );
			rig.Circuit.Feed( source, "A", 3.0 );
			check.Equal( 1.0, CircuitTestRig.Number( probe, "WiredA" ), "->A is wired" );
			check.Equal( 0.0, CircuitTestRig.Number( probe, "WiredB" ), "->B isn't" );
			rig.Circuit.Feed( source, "A", 7.0 );
			check.Equal( 4.0, CircuitTestRig.Number( probe, "Delta" ), "$A is the change since the last run" );

			check.True( CircuitChipTestRig.Errors( "@inputs A\n@trigger C" ).Length > 0, "trigger must name an input" );
			check.True( CircuitChipTestRig.Errors( "@inputs A A" ).Contains( "twice" ), "duplicate port" );
			check.Equal( "", CircuitChipTestRig.Errors( "@inputs T:table R:array E:entity" ), "tables, arrays and entities can be ports" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Program( CircuitChipComponent chip, string source )
	{
		var bundle = new CircuitChipBundle { Source = source };
		CircuitChipSystem.Program( chip, bundle, CircuitChipSystem.Compile( bundle ) );
	}
}
