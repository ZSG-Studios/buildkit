using Sandbox.UI;

/// <summary>Exercise pinned and following Wire sheets with controlled watcher messages.</summary>
public static class CircuitPulseSheetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			var holder = rig.Object( "pulse_sheet_tools" );
			holder.Enabled = false;
			var pinnedHolder = rig.Object( "pinned_wire_4" );
			pinnedHolder.Enabled = false;
			var pinned = pinnedHolder.AddComponent<CircuitWireTool>( false );
			var wire = holder.AddComponent<CircuitWireTool>( false );
			var pulse = rig.Spawn( "gate.pulse" );
			var other = rig.Spawn( "input.constant" );
			var target = new ToolMode.SelectionPoint { GameObject = pulse.GameObject, LocalTransform = new Transform() };
			pinned.FollowAim = false;
			wire.FollowAim = true;
			pinned.Aim( target );
			pinned.TogglePin();
			pinned.Aim( default );
			check.True( pinned.Pinned == pulse && pinned.SheetPart == pulse, "pinned Pulse remains after looking away" );
			wire.Aim( target );
			const string low = " | Run = true → Out = false";
			pulse.Readout = "25 Hz" + low;
			var reference = body.AddChild<Label>();
			const string key = "#circuit.sheet.effective_frequency";
			reference.Text = key;
			// Read the engine translation independently. Missing keys must show the authored circuit.lang text.
			var title = reference.Text;
			if ( string.IsNullOrWhiteSpace( title ) || title == key || title == key.Substring( 1 ) )
				title = "Effective frequency";
			var info = new CircuitWireToolSheet( pinned );
			var links = new CircuitWireToolSheet( wire );
			body.AddChild( info );
			body.AddChild( links );
			CheckSheets( check, info, links, title, "25 Hz", "true", "false" );
			var wireValue = Find( links, "pulse-frequency-value" );

			// No change to either port. Only the frequency prefix changes.
			foreach ( var rate in new[] { "0.001667 Hz", "0.000278 Hz" } )
			{
				pulse.Readout = rate + low;
				CheckSheets( check, info, links, title, rate, "true", "false" );
				check.True( wireValue == Find( links, "pulse-frequency-value" ), "Wire refresh keeps its label" );
			}

			pulse.Readout = "0 Hz | Run = false → Out = false";
			CheckSheets( check, info, links, title, "0 Hz", "false", "false" );
			pulse.Readout = "25 Hz | Run = true → Out = true";
			CheckSheets( check, info, links, title, "25 Hz", "true", "true" );
			check.True( CircuitWireToolSheet.ValueOf( pulse.Readout, "Hz" ) is null, "frequency is not a port" );
			check.Equal( "true", CircuitWireToolSheet.ValueOf( "25 Hz | Runner = false, Run = true → Out = false", "Run" ),
				"match the complete port after the prefix" );

			foreach ( var incomplete in new[] { "25 H…", "Run = true → Out = true", "" } )
			{
				pulse.Readout = incomplete;
				CheckSheets( check, info, links, title, "—", null, null );
			}

			pulse.Readout = "25 Hz" + low;
			CheckSheets( check, info, links, title, "25 Hz", "true", "false" );
			other.Readout = "25 Hz | Out = 12";
			var next = new ToolMode.SelectionPoint { GameObject = other.GameObject, LocalTransform = new Transform() };
			pinned.TogglePin();
			pinned.Aim( next );
			pinned.TogglePin();
			pinned.Aim( default );
			wire.Aim( next );
			info.Tick();
			links.Tick();
			check.True( pinned.SheetPart == other && wire.Aimed == other, "both sheets target the constant" );
			check.True( !info.Descendants.Any( x => x.HasClass( "pulse-frequency" ) ) &&
				!links.Descendants.Any( x => x.HasClass( "pulse-frequency" ) ), "only Pulse gets a frequency row" );
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
		return check.Result();
	}

	static Label Find( Panel panel, string style ) =>
		panel.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( style ) );

	static void CheckSheets( CircuitCheck check, CircuitWireToolSheet info, CircuitWireToolSheet links,
		string title, string hz, string run, string output )
	{
		info.Tick();
		links.Tick();
		CheckRow( check, info, "Pinned Wire", title, hz, run, output, "circuit-port-row", "wire-reading" );
		CheckRow( check, links, "Wire", title, hz, run, output, "circuit-port-row", "wire-reading" );
	}

	static void CheckRow( CircuitCheck check, Panel sheet, string name, string title, string hz,
		string run, string output, string portRow, string reading )
	{
		var rows = sheet.Descendants.Where( x => x.HasClass( "pulse-frequency" ) ).ToList();
		check.Equal( 1, rows.Count, name + " has one frequency row for " + hz );
		if ( rows.Count != 1 ) return;
		check.Equal( title, Find( rows[0], "pulse-frequency-title" )?.Text, name + " localized frequency title" );
		check.Equal( hz, Find( rows[0], "pulse-frequency-value" )?.Text, name + " frequency " + hz );
		if ( run is null ) return;
		foreach ( var id in new[] { "Run", "Out" } )
		{
			var row = sheet.Descendants.FirstOrDefault( x => x.HasClass( portRow ) && Find( x, "circuit-port-name" )?.Text == id );
			check.Equal( id == "Run" ? run : output, row is null ? null : Find( row, reading )?.Text,
				name + " parses " + id + " at " + hz );
		}
	}
}
