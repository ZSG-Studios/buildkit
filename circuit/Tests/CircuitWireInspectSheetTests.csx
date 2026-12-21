using Sandbox.UI;

/// <summary>One live Wire sheet for follow, pin, individual destinations and draft changes.</summary>
public static class CircuitWireInspectSheetTests
{
	static void Aim( CircuitWireTool tool, CircuitComponent part )
	{
		tool.Aim( new ToolMode.SelectionPoint { GameObject = part.GameObject, LocalTransform = new Transform() } );
	}

	static Label Reading( Panel pane, string port )
	{
		var row = pane.Descendants.FirstOrDefault( x => x.HasClass( "circuit-port-row" ) &&
			x.Descendants.OfType<Label>().Any( y => y.HasClass( "circuit-port-name" ) && y.Text == port ) );
		return row?.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "wire-reading" ) );
	}

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			var holder = rig.Object( "wire_live_settings" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitWireTool>( false );
			var source = rig.Spawn( "input.constant" );
			var left = rig.Spawn( "gate.add" );
			var right = rig.Spawn( "gate.add" );
			check.Equal( null, rig.Wire( source, "Out", left, "A" ), "first destination" );
			check.Equal( null, rig.Wire( source, "Out", right, "B" ), "second destination" );
			source.Readout = "Out = 43";
			left.Readout = "A = 43, B = 0 → Out = 43";
			Aim( tool, source );
			tool.FollowAim = true;
			var pane = new CircuitWireToolSheet( tool );
			body.AddChild( pane );
			check.True( pane.Descendants.Any( p => p.HasClass( "wire-pin" ) ) &&
				pane.Descendants.Any( p => p.HasClass( "wire-follow" ) ), "pin and follow on Wire" );
			check.Equal( "43", Reading( pane, "Out" )?.Text, "initial reading" );
			foreach ( var destination in new[] { left, right } )
			{
				var id = destination.GameObject.Id.ToString( "N" ).Substring( 0, 8 );
				var input = destination == left ? "/A" : "/B";
				var row = pane.Descendants.FirstOrDefault( p => p.HasClass( "wire-endpoint" ) &&
					p.Descendants.OfType<Label>().Any( x => x.HasClass( "wire-end-id" ) && x.Text == id ) );
				check.True( row is not null && row.Descendants.OfType<Label>().Any( x => x.HasClass( "circuit-end-port" ) && x.Text == input ) &&
					row.Descendants.Count( x => x.HasClass( "wire-edit" ) ) == 1, "one edit per fan-out destination " + input );
			}

			tool.TogglePin();
			tool.FollowAim = false;
			Aim( tool, left );
			pane.Tick();
			check.True( tool.SheetPart == source, "pin holds the watched component" );
			var reading = Reading( pane, "Out" );
			source.Readout = "Out = 89";
			pane.Tick();
			check.True( reading is not null && reading == Reading( pane, "Out" ) && reading.Text == "89", "pinned reading updates in place" );
			tool.Unpin();
			tool.FollowAim = true;
			pane.Tick();
			check.Equal( "43", Reading( pane, "A" )?.Text, "follow resumes" );
			check.Equal( 1, pane.Descendants.Count( p => p.HasClass( "wire-edit" ) ), "incoming edit" );
			tool.WirePaint = 3;
			if ( !tool.EditRoute( right, "B", CircuitCableView.Snapshot( right ) ) ) return "cannot open second connection";
			tool.DraftPaint = 6;
			tool.VisibleCable = true;
			pane.Tick();
			foreach ( var name in new[] { "wire-edit-from", "wire-edit-to", "wire-edit-source", "wire-edit-target", "wire-widths", "wire-save", "wire-cancel" } )
				check.Equal( 1, pane.Descendants.Count( p => p.HasClass( name ) ), "draft control " + name );
			check.Equal( 10, pane.Descendants.Count( p => p.HasClass( "wire-swatch" ) ), "all draft colours" );
			check.True( tool.EditFrom == source && tool.EditTo == right && tool.EditInput == "B" && tool.WirePaint == 3,
				"editing the second branch keeps the next-wire colour" );
			check.True( tool.PickEndpoint( false ), "select a destination" );
			pane.Tick();
			check.True( pane.Descendants.Any( p => p.HasClass( "wire-compatible" ) ), "free compatible input is marked" );
			check.True( tool.SetEndpoint( left, left.Ports.FindInput( "B" ) ), "draft a different free input" );
			pane.Tick();
			check.True( tool.EditTo == left && right.WireInto( "B" )?.Source == source && !left.IsWired( "B" ), "preview leaves the original live" );
			tool.CancelWire();
			pane.Tick();
			check.True( !tool.Editing && tool.WirePaint == 3 && right.WireInto( "B" )?.Source == source &&
				left.WireInto( "A" )?.Source == source && !left.IsWired( "B" ), "cancel preserves both branches" );
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
		return check.Result();
	}
}
