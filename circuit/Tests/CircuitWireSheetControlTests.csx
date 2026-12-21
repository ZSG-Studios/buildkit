using Sandbox.UI;

public static class CircuitWireSheetControlTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			var holder = rig.Object( "wire_settings_test" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitWireTool>( false );
			var source = rig.Spawn( "comms.plug" );
			var target = rig.Spawn( "comms.socket" );
			var other = rig.Spawn( "input.constant" );
			check.Equal( null, rig.Wire( other, "Out", target, "A" ), "occupied input" );
			tool.Aim( new ToolMode.SelectionPoint { GameObject = target.GameObject, LocalTransform = new Transform() } );
			target.Readout = "A = 12, B = 4";
			var pane = new CircuitWireToolSheet( tool );
			body.AddChild( pane );
			var value = pane.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "wire-reading" ) && x.Text == "12" );
			check.True( value is not null, "incoming value in wire settings" );
			target.Readout = "A = 84, B = 4";
			pane.Tick();
			check.Equal( "84", value?.Text, "live value updates without replacing the control" );
			var old = CircuitCableView.Snapshot( target );
			check.True( CircuitCableView.SetVisibility( target, "A", old, true ), "show cable" );
			pane.Tick();
			check.True( !tool.EditRoute( target, "A", old ), "old route snapshot invalid after visibility change" );
			tool.WirePaint = 6;
			var live = target.WireInto( "A" );
			var original = live?.Route?.Paint ?? 0;
			var snapshot = CircuitCableView.Snapshot( target );
			check.True( tool.EditRoute( target, "A", snapshot ), "open connected wire" );
			check.Equal( original, tool.DraftPaint, "edit starts with the connected wire's paint" );
			tool.DraftPaint = 3;
			tool.VisibleCable = true;
			pane.Tick();
			check.True( pane.Descendants.OfType<Panel>().Any( x => x.HasClass( "wire-widths" ) ), "thickness choices" );
			var swatches = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "wire-swatch" ) ).ToList();
			check.True( swatches.Count == 10 && swatches.Count( x => x.HasClass( "wire-selected" ) ) == 1 &&
				swatches[3].HasClass( "wire-selected" ), "all edit colours with just the draft selected" );
			check.True( tool.DraftPaint == 3 && tool.WirePaint == 6, "draft leaves new wire colour alone" );
			check.True( live is not null && target.WireInto( "A" ) == live && (live.Route?.Paint ?? 0) == original &&
				CircuitCableView.Snapshot( target ) == snapshot, "draft leaves connected wire untouched" );
			check.True( tool.PlaceBend( null, Vector3.Zero ), "draft point" );
			tool.SnapRoute = true;
			check.True( tool.PlaceBend( null, new Vector3( 7, 2, 1 ) ), "snap point" );
			check.Equal( new Vector3( 7, 0, 0 ), tool.RoutePoint( 1 ), "snap longest axis" );
			tool.MoveBend( 1 );
			tool.PlaceBend( null, new Vector3( 2, 9, 1 ) );
			check.Equal( new Vector3( 0, 9, 0 ), tool.RoutePoint( 1 ), "move selected point" );
			tool.RemoveBend( 0 );
			check.Equal( 1, tool.Bends, "remove by index" );
			tool.CancelWire();
			pane.Tick();
			swatches = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "wire-swatch" ) ).ToList();
			check.True( tool.WirePaint == 6 && swatches.Count == 10 && swatches[6].HasClass( "wire-selected" ) &&
				swatches.Count( x => x.HasClass( "wire-selected" ) ) == 1, "cancel restores default colour selection" );
			check.True( target.WireInto( "A" ) == live && (live?.Route?.Paint ?? 0) == original &&
				CircuitCableView.Snapshot( target ) == snapshot, "cancel preserves original paint and revision" );
			check.True( !tool.Editing && tool.Bends == 0 && target.WireInto( "A" )?.Source == other, "cancel retains live wire" );
			tool.Matching = true;
			tool.Batch.Source = source;
			tool.Batch.Preview( target, false );
			pane.Tick();
			check.True( pane.Descendants.OfType<Panel>().Count( x => x.HasClass( "wire-selected" ) && x.HasClass( "wire-choice" ) ) == 3, "three open matches checked" );
			tool.Batch.Toggle( "A" );
			pane.Tick();
			check.True( tool.Batch.Current() && tool.Batch.Selected.Count == 4, "explicitly replace occupied input" );
			check.Equal( target.WireEnds, tool.Batch.RawEnds, "raw listing separate from revision snapshot" );
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), false ), "same-endpoint edit" );
			pane.Tick();
			check.True( !tool.Batch.Current() && !tool.ManualInput( "A" ), "same endpoints with newer revision block batch" );
			check.True( !pane.Descendants.OfType<Panel>().Any( x => x.HasClass( "wire-selected" ) && x.HasClass( "wire-choice" ) ), "stale batch no longer offers old matches" );
			tool.Batch.Preview( target, false );
			check.Equal( null, rig.Wire( other, "Out", target, "B" ), "concurrent change" );
			check.True( !tool.Batch.Current() && !tool.ManualInput( "B" ), "stale preview blocks selection" );
			tool.Batch.Source = other;
			tool.Batch.Preview( target, false );
			check.True( tool.ManualInput( "B" ) && !tool.Matching && tool.PendingPort?.Id == "B", "manual selection starts at chosen input" );
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
		return check.Result();
	}
}
