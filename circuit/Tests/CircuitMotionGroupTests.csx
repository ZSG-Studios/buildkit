using Sandbox.UI;

public static class CircuitMotionGroupTests
{
	const string WireRow = "circuit-port-row";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			var holder = rig.Object( "motion_group_tools" );
			holder.Enabled = false;
			var pinnedHolder = rig.Object( "pinned_wire_3" );
			pinnedHolder.Enabled = false;
			var pinned = pinnedHolder.AddComponent<CircuitWireTool>( false );
			var wire = holder.AddComponent<CircuitWireTool>( false );
			pinned.FollowAim = false;
			wire.FollowAim = true;
			var sensor = rig.Spawn( "sensor.gps" );
			var add = rig.Spawn( "gate.add" );
			Aim( pinned, wire, sensor );
			sensor.Readout = "X = 12, Yaw = 34, Speed = 56";
			var info = new CircuitWireToolSheet( pinned );
			var links = new CircuitWireToolSheet( wire );
			body.AddChild( info );
			body.AddChild( links );
			var position = Phrase( body, "#circuit.discover.position" );
			var rotation = Phrase( body, "#circuit.discover.rotation" );
			var movement = Phrase( body, "#circuit.discover.movement" );
			var unwired = Phrase( body, "#circuit.sheet.unwired" );
			var addTitle = Phrase( body, CircuitCatalog.Find( "gate.add" ).Title );
			var groups = $"[{position}] Position X Y Z [{rotation}] Angle Pitch Yaw Roll [{movement}] Speed Velocity";
			CheckMotion( check, info, links, groups, "initial" );
			CheckReadings( check, info, links, "12", "34", "56" );
			var wireSpeed = Find( Row( links, WireRow, "Speed" ), "wire-reading" );
			const string vector = "[-1.25, 2.5, -3.75]";
			const string angle = "(-10.5, 43, 0.25)";
			const string velocity = "[4.5, -5.25, 6.75]";
			sensor.Readout = $"Angle = {angle}, Pitch = -10.5, Yaw = 43, Roll = 0.25, Speed = 65, Velocity = {velocity}, Position = {vector}, X = 21, Y = 2.5, Z = -3.75";
			CheckMotion( check, info, links, groups, "readout refresh" );
			CheckReadings( check, info, links, "21", "43", "65" );
			CheckReading( check, info, links, "Position", vector );
			CheckReading( check, info, links, "Angle", angle );
			CheckReading( check, info, links, "Velocity", velocity );
			CheckReading( check, info, links, "Z", "-3.75" );
			check.True( wireSpeed is not null && wireSpeed == Find( Row( links, WireRow, "Speed" ), "wire-reading" ),
				"Wire updates a grouped reading in place" );
			CheckPrefixedReadouts( check, vector );

			check.Equal( unwired, Find( Row( links, WireRow, "X" ), "circuit-port-ends" )?.Text, "X initially unwired" );
			check.Equal( null, rig.Wire( sensor, "X", add, "A" ), "wire Motion X to Add A" );
			CheckMotion( check, info, links, groups, "link refresh" );
			var x = Row( links, WireRow, "X" );
			check.True( x?.HasClass( "wire" ) == true, "grouped X row shows its live outgoing link" );
			check.Equal( "→", Find( x, "circuit-port-arrow" )?.Text, "outgoing direction" );
			check.Equal( addTitle, Find( x, "circuit-end-part" )?.Text, "outgoing part label" );
			check.Equal( "/A", Find( x, "circuit-end-port" )?.Text, "outgoing port label" );
			check.Equal( unwired, Find( Row( links, WireRow, "Y" ), "circuit-port-ends" )?.Text, "adjacent Y remains unwired" );

			Aim( pinned, wire, add );
			info.Tick();
			links.Tick();
			check.Equal( "A B Out", Rows( info, WireRow ), "Pinned Wire Add stays flat" );
			check.Equal( "A B Out", Rows( links, WireRow ), "Wire Add stays flat" );
			var a = Row( links, WireRow, "A" );
			check.Equal( "←", Find( a, "circuit-port-arrow" )?.Text, "incoming direction" );
			check.Equal( "/X", Find( a, "circuit-end-port" )?.Text, "incoming port label" );

			Aim( pinned, wire, sensor );
			CheckMotion( check, info, links, groups, "return to sensor" );
			check.Equal( "/A", Find( Row( links, WireRow, "X" ), "circuit-end-port" )?.Text, "return retains endpoint" );
			var link = add.WireInto( "A" );
			if ( link is not null ) CircuitWiring.RemoveWire( add, link );
			CheckMotion( check, info, links, groups, "unlink refresh" );
			x = Row( links, WireRow, "X" );
			check.Equal( unwired, Find( x, "circuit-port-ends" )?.Text, "unlink restores X to unwired" );
			check.True( x?.HasClass( "wire" ) == false && Find( x, "circuit-end-port" ) is null, "unlink removes the stale endpoint" );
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

	static string Phrase( Panel body, string token )
	{
		var label = body.AddChild<Label>();
		label.Text = token;
		return label.Text;
	}

	static Label Find( Panel panel, string style ) =>
		panel?.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( style ) );

	static Panel Row( Panel sheet, string style, string id ) =>
		sheet.Descendants.FirstOrDefault( x => x.HasClass( style ) && Find( x, "circuit-port-name" )?.Text == id );

	static string Rows( Panel sheet, string style ) => string.Join( " ", sheet.Descendants
		.Where( x => x.HasClass( "motion-group" ) || x.HasClass( style ) )
		.Select( x => x.HasClass( "motion-group" ) ? "[" + (x as Label)?.Text + "]" : Find( x, "circuit-port-name" )?.Text ) );

	static void CheckMotion( CircuitCheck check, CircuitWireToolSheet info, CircuitWireToolSheet links, string groups, string phase )
	{
		info.Tick();
		links.Tick();
		check.Equal( groups, Rows( info, WireRow ), "Pinned Wire Motion groups and ports after " + phase );
		check.Equal( groups, Rows( links, WireRow ), "Wire Motion groups and ports after " + phase );
	}

	static void CheckReadings( CircuitCheck check, Panel info, Panel links, string x, string yaw, string speed )
	{
		CheckReading( check, info, links, "X", x );
		CheckReading( check, info, links, "Yaw", yaw );
		CheckReading( check, info, links, "Speed", speed );
	}

	static void CheckReading( CircuitCheck check, Panel info, Panel links, string id, string value )
	{
		check.Equal( value, Find( Row( info, WireRow, id ), "wire-reading" )?.Text, "Pinned Wire live " + id );
		check.Equal( value, Find( Row( links, WireRow, id ), "wire-reading" )?.Text, "Wire live " + id );
	}

	static void CheckPrefixedReadouts( CircuitCheck check, string vector )
	{
		var chip = $"ops 12, 34 µs | A = {vector}, B = 4 → Out = 7";
		check.Equal( vector, CircuitWireToolSheet.ValueOf( chip, "A" ), "Chip prefix preserves the vector input" );
		check.Equal( "4", CircuitWireToolSheet.ValueOf( chip, "B" ), "Chip scalar after vector" );
		check.Equal( "7", CircuitWireToolSheet.ValueOf( chip, "Out" ), "Chip output after the arrow" );
		const string pulse = "25 Hz | Run = true → Out = false";
		check.Equal( "true", CircuitWireToolSheet.ValueOf( pulse, "Run" ), "Pulse prefix preserves Run" );
		check.Equal( "false", CircuitWireToolSheet.ValueOf( pulse, "Out" ), "Pulse output after the arrow" );
		check.Equal( null, CircuitWireToolSheet.ValueOf( pulse, "Hz" ), "Pulse frequency is not a port" );
	}
}
