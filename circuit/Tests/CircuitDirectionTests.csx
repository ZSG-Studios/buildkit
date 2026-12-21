using Sandbox.UI;

/// <summary>The sheets must resolve live readings on the correct side of the port list.</summary>
public static class CircuitDirectionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			var holder = rig.Object( "direction_test_tools" );
			holder.Enabled = false;
			var pinnedHolder = rig.Object( "pinned_wire_2" );
			pinnedHolder.Enabled = false;
			var pinned = pinnedHolder.AddComponent<CircuitWireTool>( false );
			var wire = holder.AddComponent<CircuitWireTool>( false );
			pinned.FollowAim = false;
			wire.FollowAim = true;

			var weight = (CircuitWeight)rig.Spawn( "physics.weight" );
			weight.BaseMass = 80f;
			weight.RunEvaluate();
			check.Equal( 0.0, weight.Input( "Mass" ).Number, "Weight has no Mass input" );
			check.Equal( 80.0, weight.Output( "Mass" ).Number, "Weight reports the configured fallback" );
			weight.Readout = weight.Describe();
			Aim( pinned, wire, weight );

			var info = new CircuitWireToolSheet( pinned );
			var links = new CircuitWireToolSheet( wire );
			body.AddChild( info );
			body.AddChild( links );
			CheckWeight( check, info, links, 0, 80, "configured fallback" );

			weight.BaseMass = 96f;
			weight.RunEvaluate();
			check.Equal( 96.0, weight.Output( "Mass" ).Number, "only Weight's output changed" );
			weight.Readout = weight.Describe();
			CheckWeight( check, info, links, 0, 96, "output-only refresh" );

			var cap = (double)CircuitHost.Limits().MaxMass;
			var requested = cap + 10;
			rig.Feed( weight, "Mass", requested );
			weight.RunEvaluate();
			check.Equal( requested, weight.Input( "Mass" ).Number, "Weight retains the requested Mass" );
			check.Equal( cap, weight.Output( "Mass" ).Number, "Weight reports the capped Mass" );
			weight.Readout = weight.Describe();
			CheckWeight( check, info, links, requested, cap, "nonzero input and capped output" );

			var constant = (CircuitConstant)rig.Spawn( "input.constant" );
			constant.Value = 12f;
			constant.RunEvaluate();
			constant.Readout = constant.Describe();
			Aim( pinned, wire, constant );
			info.Tick();
			links.Tick();
			CheckPort( check, info, links, "Out", true, "12", "output-only component" );
			CheckConstantMessage( check, info, links, constant, "a\"b", "Constant text with an internal quote" );
			CheckConstantMessage( check, info, links, constant, "5\"", "Constant text with a trailing quote" );

			var lamp = rig.Spawn( "display.lamp" );
			rig.Feed( lamp, "Level", 0.25 );
			lamp.Readout = lamp.Describe();
			Aim( pinned, wire, lamp );
			info.Tick();
			links.Tick();
			CheckPort( check, info, links, "Level", false, Numeric( 0.25 ), "input-only component" );

			var chip = (CircuitChipComponent)rig.Spawn( "chip" );
			chip.PortSpec = "in:Mass:number out:MASS:number";
			chip.Redeclare();
			Aim( pinned, wire, chip );
			const string prefix = "ops 12, 34 µs | ";
			CheckChip( check, info, links, chip, prefix + "Mass = 17 → MASS = 29", "17", "29", "Chip prefixed reply" );
			CheckChip( check, info, links, chip, prefix + "Mass = 18 → ", "18", "—", "Chip reply missing output" );
			CheckChip( check, info, links, chip, prefix + " → MASS = 31", "—", "31", "Chip reply missing input" );

			chip.PortSpec = "in:Mass:number in:Note:string out:MASS:number";
			chip.Redeclare();
			var note = CircuitValue.Of( "ready" );
			check.True( chip.Accept( "Note", note ), "Chip accepts its final text input" );
			chip.SetOutput( "MASS", CircuitValue.Of( 31.0 ) );
			chip.Readout = chip.Describe();
			check.True( chip.Readout.Contains( "Note = " + note + " → MASS = 31" ), "production readout places text before the arrow" );
			info.Tick();
			links.Tick();
			CheckPort( check, info, links, "Note", false, note.ToString(), "Chip final text input" );
			CheckPort( check, info, links, "MASS", true, "31", "Chip output after final text input" );
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
		return check.Result();
	}

	static void Aim( CircuitWireTool pinned, CircuitWireTool wire, CircuitComponent part )
	{
		var point = new ToolMode.SelectionPoint { GameObject = part.GameObject, LocalTransform = new Transform() };
		if ( pinned.Pinned.IsValid() ) pinned.TogglePin();
		pinned.Aim( point );
		pinned.TogglePin();
		pinned.Aim( default );
		wire.Aim( point );
	}

	static string Numeric( double value ) => CircuitValue.Of( value ).ToString();

	static void CheckWeight( CircuitCheck check, CircuitWireToolSheet info, CircuitWireToolSheet links,
		double input, double output, string phase )
	{
		info.Tick();
		links.Tick();
		CheckPort( check, info, links, "Mass", false, Numeric( input ), phase );
		CheckPort( check, info, links, "Mass", true, Numeric( output ), phase );
	}

	static Label Text( Panel panel, string style ) =>
		panel?.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( style ) );

	static void CheckConstantMessage( CircuitCheck check, CircuitWireToolSheet info, CircuitWireToolSheet links,
		CircuitConstant constant, string message, string phase )
	{
		constant.Message = message;
		constant.RunEvaluate();
		check.Equal( message, constant.Output( "Text" ).Text, phase + " reaches the real Text output" );
		constant.Readout = constant.Describe();
		info.Tick();
		links.Tick();
		CheckPort( check, info, links, "Out", true, "12", phase );
		CheckPort( check, info, links, "Text", true, CircuitValue.Of( message ).ToString(), phase );
	}

	static void CheckChip( CircuitCheck check, CircuitWireToolSheet info, CircuitWireToolSheet links,
		CircuitChipComponent chip, string readout, string input, string output, string phase )
	{
		chip.Readout = readout;
		info.Tick();
		links.Tick();
		CheckPort( check, info, links, "Mass", false, input, phase );
		CheckPort( check, info, links, "MASS", true, output, phase );
	}

	static void CheckPort( CircuitCheck check, Panel info, Panel links, string id, bool output, string expected, string phase )
	{
		var icon = output ? "logout" : "login";
		var pinnedRows = info.Descendants.Where( row => row.HasClass( "circuit-port-row" ) &&
			Text( row, "circuit-port-name" )?.Text == id && row.Descendants.OfType<IconPanel>()
				.Any( glyph => glyph.HasClass( "port-direction" ) && glyph.Text == icon ) ).ToList();
		var wireRows = links.Descendants.Where( row => row.HasClass( "circuit-port-row" ) &&
			Text( row, "circuit-port-name" )?.Text == id && row.Descendants.OfType<IconPanel>()
				.Any( glyph => glyph.HasClass( "port-direction" ) && glyph.Text == icon ) ).ToList();

		var port = $"{id} {(output ? "output" : "input")} after {phase}";
		check.Equal( 1, pinnedRows.Count, "Pinned Wire row count for " + port );
		check.Equal( 1, wireRows.Count, "Wire row count for " + port );
		check.Equal( expected, Text( pinnedRows.FirstOrDefault(), "wire-reading" )?.Text, "Pinned Wire " + port );
		check.Equal( expected, Text( wireRows.FirstOrDefault(), "wire-reading" )?.Text, "Wire " + port );
	}
}
