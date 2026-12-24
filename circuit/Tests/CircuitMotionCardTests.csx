/// <summary>Motion Sensor cards use display order without changing the underlying port objects or ray targets.</summary>
public static class CircuitMotionCardTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var gps = rig.Spawn( "sensor.gps", Vector3.Up * 600f );
			var native = gps.Ports.Outputs.ToList();
			var markers = new List<CircuitPortMarker>();
			CircuitPortPick.BuildCards( gps, markers );
			var ids = new[] { "Position", "X", "Y", "Z", "Angle", "Pitch", "Yaw", "Roll", "Speed", "Velocity" };
			check.Equal( ids.Length, markers.Count, "one selectable card per output" );
			if ( markers.Count != ids.Length ) return check.Result();
			for ( int i = 0; i < ids.Length; i++ )
			{
				var marker = markers[i];
				var title = i == 0 ? "#circuit.discover.position" : i == 4 ? "#circuit.discover.rotation" :
					i == 8 ? "#circuit.discover.movement" : null;
				check.Equal( title, marker.Heading, ids[i] + " group start" );
				check.True( marker.Port == gps.Ports.FindOutput( ids[i] ) && !marker.Port.IsInput &&
					marker.Row == 0 && marker.Column == i && marker.Spread == ids.Length, ids[i] + " original output" );
			}
			var tool = rig.Object( "circuit_motion_card_tool" ).AddComponent<CircuitWireTool>( false );
			var layout = new CircuitPortCardLayout();
			var centre = CircuitWireDrawer.Center( gps.GameObject );
			var camera = Game.ActiveScene.Camera;
			var up = camera.IsValid() ? camera.WorldRotation.Up : Vector3.Up;
			var forward = camera.IsValid() ? camera.WorldRotation.Forward : Vector3.Forward;
			// A bare rig device has no renderer. Match the tool's 50-unit fallback height.
			foreach ( var distance in new[] { 36f, 96f } )
			{
				var eye = centre - forward * distance;
				layout.Place( markers, centre, 25f, eye, up );
				check.True( layout.Motion && layout.Rows == 5 && layout.Columns == 3 && layout.InputColumns == 0,
					"one title row and three output columns" );
				check.True( MathF.Abs( Vector3.Dot( markers[4].Position - centre, layout.View.Right ) ) < 0.001f,
					"middle motion column is directly above the sensor" );
				var depth = Vector3.Dot( layout.Centre - eye, layout.View.Forward );
				var top = Vector3.Dot( layout.Centre - eye, layout.View.Up ) + layout.Rows * 0.5f * CircuitPortCardLayout.CellHeight * layout.Unit;
				check.True( top < depth * 0.47f, "card titles inside 96-unit capture projection at " + distance );
				tool.AimAtPorts( gps, new Ray( eye, forward ) );
				for ( int i = 0; i < markers.Count; i++ )
				{
					var column = i / 4;
					var row = 1 + i % 4;
					var slot = layout.Centre + layout.View.Right * ((column - 1) * CircuitPortCardLayout.CellWidth * layout.Unit)
						+ layout.View.Up * ((2 - row) * CircuitPortCardLayout.CellHeight * layout.Unit);
					check.True( layout.ColumnOf( markers[i] ) == column && slot.Distance( markers[i].Position ) < 0.001f,
						ids[i] + " drawn slot matches ray centre" );
					if ( i % 4 == 0 )
					{
						var title = slot + layout.View.Up * (CircuitPortCardLayout.CellHeight * layout.Unit);
						check.True( layout.Pick( markers, new Ray( eye, (title - eye).Normal ) ) is null, ids[i] + " title is not a port" );
					}
					var ray = new Ray( eye, (markers[i].Position - eye).Normal );
					check.True( layout.Pick( markers, ray ) == markers[i], ids[i] + " card centre" );
					tool.AimAtPorts( null, ray );
					check.True( tool.Aimed == gps && tool.AimedPort == gps.Ports.FindOutput( ids[i] ), ids[i] + " retained aim at " + distance );
				}
				var blank = markers[9].Position - layout.View.Up * (CircuitPortCardLayout.CellHeight * layout.Unit);
				check.True( layout.Pick( markers, new Ray( eye, (blank - eye).Normal ) ) is null, "no phantom third movement card" );
			}
			check.True( native.SequenceEqual( gps.Ports.Outputs ), "native output order preserved" );
			CheckProjection( check, markers );
			var add = rig.Spawn( "gate.add" );
			var normal = new List<CircuitPortMarker>();
			CircuitPortPick.Build( add.Ports, normal );
			CircuitPortPick.BuildCards( add, markers );
			layout.Place( markers, centre, 25f, centre - forward * 96f, up );
			check.True( !layout.Motion && layout.InputColumns == 1 && layout.Columns == 2 &&
				layout.Rows == Math.Max( add.Ports.Inputs.Count, add.Ports.Outputs.Count ), "Add restores native geometry" );
			check.Equal( normal.Count, markers.Count, "non-motion card count" );
			for ( int i = 0; i < Math.Min( normal.Count, markers.Count ); i++ )
				check.True( markers[i].Heading is null && markers[i].Port == normal[i].Port &&
					markers[i].Column == normal[i].Column && markers[i].Row == normal[i].Row &&
					markers[i].Spread == normal[i].Spread, "unchanged Add card " + i );
			CheckProjection( check, markers );
			var ports = new CircuitPorts();
			for ( var i = 0; i < 17; i++ ) ports.Input( "Input" + i, CircuitType.Number );
			for ( var i = 0; i < 9; i++ ) ports.Output( "Output" + i, CircuitType.Number );
			CircuitPortPick.Build( ports, markers );
			CheckProjection( check, markers );
			CheckArea( check, markers );
			CheckBrief( check );
			CircuitPortPick.BuildCards( null, markers );
			check.Equal( 0, markers.Count, "lost aim clears cards" );
			return check.Result();
		}
		finally { rig.Dispose(); }
	}

	// Cards stay inside the free part of the view, clear of each other, and a ray through each one still picks it.
	static void CheckArea( CircuitCheck check, List<CircuitPortMarker> markers )
	{
		var layout = new CircuitPortCardLayout();
		var bounds = new BBox( new Vector3( -5, -5, -5 ), new Vector3( 5, 5, 5 ) );
		var areas = new[] { new CircuitCardArea( -0.97f, 0.97f, -0.54f, 0.26f ), new CircuitCardArea( -0.72f, 0.1f, -0.54f, 0.26f ),
			new CircuitCardArea( -1.3f, 0.7f, -0.54f, 0.2f ) };
		foreach ( var area in areas )
			foreach ( var at in new[] { new Vector3( 96, 0, 0 ), new Vector3( 96, -60, 40 ), new Vector3( 96, 60, -40 ), new Vector3( 4, 0, 0 ) } )
			{
				layout.PlaceProjected( markers, bounds, new Transform( at ), Vector3.Zero, Rotation.Identity, area );
				var inside = true;
				var picked = true;
				foreach ( var card in markers )
				{
					var z = Vector3.Dot( card.Position, Vector3.Forward );
					var x = Vector3.Dot( card.Position, Vector3.Right );
					var y = Vector3.Dot( card.Position, Vector3.Up );
					var width = CircuitPortCardLayout.CellWidth * layout.Unit * 0.5f;
					var height = CircuitPortCardLayout.CellHeight * layout.Unit * 0.5f;
					inside &= (x - width) / z >= area.Left - 0.001f && (x + width) / z <= area.Right + 0.001f &&
						(y - height) / z >= area.Bottom - 0.001f && (y + height) / z <= area.Top + 0.001f;
					var ray = new Ray( Vector3.Zero, card.Position.Normal );
					picked &= layout.Pick( markers, ray ) == card && layout.CardDepth( ray ) > 0f && layout.Reach( ray ) > 0f;
				}
				check.True( inside, $"cards inside {area.Left} to {area.Right} with the part at {at}" );
				check.True( picked, $"every card picks its port in {area.Left} to {area.Right} with the part at {at}" );
			}
		layout.PlaceProjected( markers, bounds, new Transform( new Vector3( 96, 0, 0 ) ), Vector3.Zero, Rotation.Identity, areas[0] );
		check.True( layout.Rows < CircuitPortCardLayout.RowsPerColumn, "a low header makes the cards use more columns" );

		// Turn the view towards each card, as a player does with the crosshair, then away from the part.
		var part = new Vector3( 120, 0, 0 );
		foreach ( var area in new[] { new CircuitCardArea( -1f, 1f, -0.55f, 0.27f, true ), new CircuitCardArea( -0.74f, 0.74f, -0.55f, 0.27f, true ) } )
		{
			foreach ( var card in markers )
			{
				var camera = Rotation.Identity;
				for ( var i = 0; i < 40; i++ )
				{
					layout.PlaceProjected( markers, bounds, new Transform( part ), Vector3.Zero, camera, area );
					camera = Rotation.LookAt( card.Position.Normal );
				}
				layout.PlaceProjected( markers, bounds, new Transform( part ), Vector3.Zero, camera, area );
				var ray = new Ray( Vector3.Zero, camera.Forward );
				check.True( layout.Pick( markers, ray ) == card && !layout.Lost( markers, part, 5f, ray, area ), $"crosshair reaches {card.Port.Id} in a view {area.Width} wide" );
			}
			foreach ( var away in new[] { new Angles( 60, 0, 0 ), new Angles( -70, 0, 0 ), new Angles( 0, 60, 0 ), new Angles( 0, -60, 0 ) } )
			{
				var camera = away.ToRotation();
				layout.PlaceProjected( markers, bounds, new Transform( part ), Vector3.Zero, camera, area );
				check.True( layout.Lost( markers, part, 5f, new Ray( Vector3.Zero, camera.Forward ), area ), $"cards go when the view turns away by {away}" );
			}
		}
	}

	static void CheckBrief( CircuitCheck check )
	{
		check.Equal( "A = 1, B = [1,2,3] → Out = \"x,y\"", CircuitWireTool.Brief( "A = 1,B = [1,2,3]→Out = \"x,y\"" ), "spaces between readings only" );
		check.Equal( "A = 1, B = 2 → Out = 3", CircuitWireTool.Brief( "A = 1, B = 2 → Out = 3" ), "a spaced readout stays the same" );
		var many = string.Join( ",", Enumerable.Range( 1, 30 ).Select( i => $"Port{i} = {i}" ) );
		check.Equal( "Port1 = 1, Port2 = 2, Port3 = 3, Port4 = 4, Port5 = 5, Port6 = 6, …", CircuitWireTool.Brief( many ), "the first readings of many" );
		check.Equal( CircuitWireTool.BriefLength, CircuitWireTool.Brief( new string( 'x', 400 ) ).Length, "one long reading is cut" );
		check.True( CircuitWireTool.Brief( null ) is null, "no readout" );
	}
	// The off-centre pivot is four units behind the box centre. Rolling the model puts
	// its scaled Z extent across the screen. The near and far edges project differently.
	static void CheckProjection( CircuitCheck check, List<CircuitPortMarker> markers )
	{
		var layout = new CircuitPortCardLayout();
		var bounds = new BBox( new Vector3( 0, -2, -10 ), new Vector3( 8, 2, 10 ) );
		foreach ( var side in new[] { -1f, 1f } )
		{
			var model = new Transform( Vector3.Forward * 96f + Vector3.Right * (side * 32f) - Vector3.Up * 26f,
				new Angles( 0, 0, 90 ).ToRotation(), new Vector3( 1, 1, 2 ) );
			layout.PlaceProjected( markers, bounds, model, Vector3.Zero, Rotation.Identity );
			var left = float.MaxValue;
			var right = float.MinValue;
			foreach ( var card in markers )
			{
				var x = Vector3.Dot( card.Position, Vector3.Right );
				var z = Vector3.Dot( card.Position, Vector3.Forward );
				var half = CircuitPortCardLayout.CellWidth * layout.Unit * 0.5f;
				left = Math.Min( left, (x - half) / z );
				right = Math.Max( right, (x + half) / z );
				var ray = new Ray( Vector3.Zero, card.Position.Normal );
				check.True( layout.CardDepth( ray ) > 0 && layout.Pick( markers, ray ) == card, "projected pick " + card.Port.Id );
			}
			var expected = side * (12f / 104f + 52f / 96f) * 0.5f;
			check.True( MathF.Abs( (left + right) * 0.5f - expected ) < 0.0001f,
				"full card grid centred on the rolled model at side " + side );
		}
	}
}
