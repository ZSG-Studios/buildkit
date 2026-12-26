using Sandbox.UI;

public static class CircuitMultiBatchSheetTests
{
	static int Count( Panel pane, string name ) =>
		pane.Descendants.OfType<Panel>().Count( x => x.HasClass( name ) );

	static int CheckedInputs( Panel row ) =>
		row.Descendants.OfType<Panel>().Count( x => x.HasClass( "batch-input" ) && x.HasClass( "wire-selected" ) );

	static void CheckIntrinsicGroups( CircuitCheck check, Panel pane, int expected, string phase )
	{
		var groups = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "batch-target" ) ).ToList();
		check.Equal( expected, groups.Count, phase + " has one group per destination" );
		for ( var i = 0; i < groups.Count; i++ )
		{
			var group = groups[i];
			check.True( (group.Style.FlexDirection ?? FlexDirection.Row) == FlexDirection.Column,
				$"{phase} destination {i + 1} stacks its rows without the stylesheet" );
			check.True( (group.Style.FlexShrink ?? 1) == 0,
				$"{phase} destination {i + 1} preserves its height in a short pane" );
			check.Equal( Length.Percent( 100 ), group.Style.Width ?? Length.Pixels( 0 ),
				$"{phase} destination {i + 1} fills the pane width" );
			var title = group.Descendants.FirstOrDefault( x => x.HasClass( "batch-title" ) );
			check.True( title is not null && (title.Style.FlexGrow ?? 0) == 1,
				$"{phase} destination {i + 1} reserves space for its title" );
		}

		foreach ( var role in new[] { "batch-actions", "batch-input", "batch-apply" } )
		{
			var controls = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( role ) ).ToList();
			check.True( controls.Count > 0 && controls.All( x => (x.Style.FlexShrink ?? 1) == 0 &&
				(x.Style.FlexWrap ?? (Wrap)(-1)) == Wrap.Wrap ), phase + " wraps and preserves " + role );
		}
	}

	static CircuitChipComponent Bank( CircuitTestRig rig, string direction )
	{
		var bank = rig.Object( "batch_bank" ).AddComponent<CircuitChipComponent>( false );
		bank.PortSpec = string.Join( " ", Enumerable.Range( 0, 17 ).Select( i => $"{direction}:P{i}:number" ) );
		bank.Redeclare();
		return bank;
	}

	static void Capacity( CircuitTestRig rig, CircuitCheck check )
	{
		var batch = new CircuitBatch { Source = Bank( rig, "out" ) };
		for ( var i = 0; i < 4; i++ )
			check.True( batch.AddTarget( Bank( rig, "in" ) ), "collect bank " + i );
		var rows = batch.Rows();
		if ( rows.Count != 4 ) return;
		check.Equal( 64, batch.TotalSelected(), "four banks share one input limit" );
		check.Equal( 13, rows[3].Selected.Count, "fourth bank receives remaining slots" );
		var next = rows[3].Target.Ports.Inputs.FirstOrDefault( p => !rows[3].Selected.Contains( p.Id ) )?.Id;
		check.True( next is not null, "overflow bank has unselected inputs" );
		if ( next is null ) return;
		rows[3].Toggle( next );
		check.True( !rows[3].Selected.Contains( next ) && batch.TotalSelected() == 64, "refuse input 65" );
		rows[0].Toggle( "P0" );
		rows[3].Toggle( next );
		check.True( rows[3].Selected.Contains( next ) && batch.TotalSelected() == 64, "reuse freed slot across rows" );
	}

	public static string Run()
	{
		var check = new CircuitCheck();
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "missing local player for batch tool";
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			CircuitLimits.Links().Clear();
			Capacity( rig, check );
			var holder = rig.Keep( new GameObject( player.GameObject, true, "batch_sheet_test" ) );
			var tool = holder.AddComponent<CircuitWireTool>( false );
			var source = rig.Spawn( "comms.plug", new Vector3( 0, 0, 600 ) );
			var other = rig.Spawn( "input.constant", new Vector3( 100, 0, 600 ) );
			var targets = new List<CircuitComponent>();
			for ( var i = 0; i < 5; i++ )
				targets.Add( rig.Spawn( "comms.socket", new Vector3( 250, i * 40, 600 ) ) );
			Ownable.Set( source.GameObject, Connection.Local );
			Ownable.Set( other.GameObject, Connection.Local );
			foreach ( var socket in targets ) Ownable.Set( socket.GameObject, Connection.Local );
			check.Equal( null, rig.Wire( other, "Out", targets[2], "A" ), "occupy third socket A" );
			var listener = rig.Object( "batch_listener" ).AddComponent<CircuitTestListener>();
			tool.Matching = true;
			var batch = tool.Batch;
			batch.Source = source;
			check.True( batch.AddTarget( targets[0] ), "first target" );
			check.True( !batch.AddTarget( targets[0] ), "duplicate before cap" );
			for ( var i = 1; i < 4; i++ )
				check.True( batch.AddTarget( targets[i] ), "collect socket " + i );
			check.True( !batch.AddTarget( targets[4] ), "fifth refused" );
			var rows = batch.Rows();
			check.Equal( 4, rows.Count, "four targets retained" );
			if ( rows.Count != 4 ) return check.Result();
			for ( var i = 0; i < 4; i++ )
				check.True( rows[i].Target == targets[i], "preserve destination order " + i );
			check.True( rows[0] == batch && !rows[2].Selected.Contains( "A" ) && batch.TotalSelected() == 15,
				"only occupied match skipped" );
			var pane = new CircuitWireToolSheet( tool );
			body.AddChild( pane );
			check.Equal( 4, Count( pane, "batch-target" ), "one group per device" );
			CheckIntrinsicGroups( check, pane, 4, "initial preview" );
			check.Equal( 4, Count( pane, "batch-remove" ), "individual removal" );
			// The plug's outputs carry any value, so each of the socket's other inputs is the player's to choose.
			foreach ( var group in pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "batch-target" ) ) )
				check.Equal( "Eject Range Weld", string.Join( " ", group.Descendants.OfType<Panel>().Where( x => x.HasClass( "batch-ambiguous" ) )
					.Select( x => x.Children.OfType<Label>().First().Text ) ), "manual Eject, Range and Weld on each socket" );
			check.Equal( 1, Count( pane, "batch-limit" ), "fifth refusal visible" );
			check.Equal( 1, Count( pane, "batch-occupied" ), "one occupied input" );
			check.Equal( 15, CheckedInputs( pane ), "open inputs selected" );
			check.Equal( 1, Count( pane, "batch-apply" ), "can apply current batch" );

			rows[2].Toggle( "A" );
			rows[1].Toggle( "B" );
			pane.Tick();
			var groups = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "batch-target" ) ).ToArray();
			check.True( groups.Length == 4 && CheckedInputs( groups[1] ) == 3 && CheckedInputs( groups[2] ) == 4 &&
				Count( groups[2], "batch-occupied" ) == 1, "same total redraws correct individual rows" );
			var target = targets[2];
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), true ), "edit occupied cable" );
			pane.Tick();
			check.True( batch.Current() && !batch.AllCurrent() && !tool.ManualInputFor( rows[2], "Eject" ), "third snapshot stale" );
			check.True( Count( pane, "batch-stale" ) == 1 && Count( pane, "batch-refresh" ) == 1 &&
				Count( pane, "batch-apply" ) == 0, "one stale row blocks all" );
			batch.RefreshTargets( false );
			pane.Tick();
			check.True( batch.AllCurrent() && batch.TotalSelected() == 15 && Count( pane, "batch-apply" ) == 1 &&
				Count( pane, "batch-stale" ) == 0, "refresh skips occupied" );
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), false ), "second edit" );
			check.True( !batch.AllCurrent(), "second edit stales refreshed preview" );
			batch.RemoveTarget( batch.Rows()[2] );
			pane.Tick();
			check.True( batch.AllCurrent() && Count( pane, "batch-target" ) == 3 && Count( pane, "batch-apply" ) == 1,
				"remove stale row without losing remaining matches" );
			CheckIntrinsicGroups( check, pane, 3, "after removing a destination" );
			check.True( batch.AddTarget( target ), "recollect edited socket" );
			batch.RefreshTargets( true );
			check.Equal( 16, batch.TotalSelected(), "replace all includes occupied" );
			foreach ( var row in batch.Rows() )
				foreach ( var id in row.Selected.ToArray() ) row.Toggle( id );
			pane.Tick();
			check.True( batch.TotalSelected() == 0 && Count( pane, "batch-apply" ) == 0, "no empty Apply" );
			tool.ApplyBatch();
			batch.RefreshTargets( false );
			batch.Rows()[1].Toggle( "B" );
			batch.RemoveTarget( batch );
			pane.Tick();
			check.True( batch.Target == targets[1] && !batch.Selected.Contains( "B" ) && batch.AllCurrent() &&
				Count( pane, "batch-target" ) == 3, "promote second with choices intact" );
			check.True( tool.ManualInputFor( batch.Rows()[1], "Eject" ) && tool.PendingPart == targets[3] &&
				tool.PendingPort?.Id == "Eject" && !tool.Matching, "manual input uses its own destination" );
			tool.CancelWire();
			tool.Matching = true;
			batch.Source = source;
			batch.AddTarget( targets[0] );
			batch.AddTarget( targets[1] );
			batch.Preview( target, false );
			check.True( batch.Rows().Count == 1 && batch.Target == target, "single preview resets prior collection" );
			batch.ClearTargets();
			check.True( batch.Source == source && batch.Rows().Count == 0, "clear keeps source" );
			for ( var i = 0; i < 4; i++ ) batch.AddTarget( targets[i] );
			batch.Rows()[1].Toggle( "B" );
			check.True( listener.Started == 0 && target.WireInto( "A" )?.Source == other, "preview did not commit" );
			tool.ApplyBatch();
			check.True( listener.Started == 1 && listener.Posted == 1 && batch.Rows().Count == 0, "one completed tool action" );
			for ( var i = 0; i < 4; i++ )
			{
				foreach ( var id in new[] { "A", "B", "C", "D" } )
				{
					var wire = targets[i].WireInto( id );
					if ( i == 1 && id == "B" ) check.True( wire is null, "unchecked input omitted" );
					else if ( i == 2 && id == "A" ) check.True( wire?.Source == other, "occupied input retained" );
					else check.True( wire?.Source == source && wire.Output == "Out" + id, $"socket {i} input {id}" );
				}
			}
			check.True( !targets[4].IsWired( "A" ), "refused destination untouched" );
		}
		finally
		{
			CircuitLimits.Links().Clear();
			body.Delete( true );
			rig.Dispose();
		}
		return check.Result();
	}
}
