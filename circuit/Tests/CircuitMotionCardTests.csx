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
			CircuitPortPick.BuildCards( null, markers );
			check.Equal( 0, markers.Count, "lost aim clears cards" );
			return check.Result();
		}
		finally { rig.Dispose(); }
	}
}
