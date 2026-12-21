using Sandbox.UI;

public static class CircuitEditPreviewTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var place = new CircuitPlacer( true );
		place.Choose( "gate.or" );
		place.Editing = true;
		var sheet = new CircuitCatalogSheet( place, true );
		try
		{
			var button = rig.Spawn( "input.button" );
			var gate = rig.Spawn( "gate.and" );
			var sink = rig.Spawn( "gate.not" );
			check.Equal( null, rig.Wire( button, "Out", gate, "A" ), "incoming wire" );
			check.Equal( null, rig.Wire( gate, "Out", sink, "A" ), "outgoing wire" );
			CircuitSystem.Step( 0.02f );
			var preview = place.Preview;
			check.True( preview.Update( gate, "gate.or", null, 1 ), "valid gate edit" );
			check.True( preview.Removes && preview.Ports.Contains( "Out" ), "function change resets matching ports" );
			var pose = CircuitEditPreview.Pose( gate, CircuitLooks.Find( "gate.or" ), 1 );
			check.Near( gate.WorldPosition, pose.Position, 0.001f, "same gate mount" );
			sheet.ShowConnections( gate );
			check.Equal( 1, sheet.Descendants.OfType<Label>().Count( x => x.HasClass( "port-link" ) ), "only proposed ports before receipt" );
			var nonce = preview.Press();
			check.True( nonce != Guid.Empty && !preview.Waiting && preview.LossRows is null && preview.Summary.Contains( "?" ),
				"local links cannot authorize confirmation" );
			var rows = $"input.button [{button.GameObject.Id}].Out → gate.and [{gate.GameObject.Id}].A\n" +
				$"gate.and [{gate.GameObject.Id}].Out → gate.not [{sink.GameObject.Id}].A";
			check.True( preview.Receive( nonce, rows ) && preview.Waiting && preview.LossRows == rows &&
				preview.Summary.Contains( "−2" ), "matching host receipt arms both losses" );
			sheet.ShowConnections( gate );
			check.Equal( 3, sheet.Descendants.OfType<Label>().Count( x => x.HasClass( "port-link" ) ), "new ports and both authorized links" );
			place.Editing = false;
			check.True( !preview.HasTarget && !preview.Waiting && preview.LossRows is null, "cancel disarms" );
			check.True( gate.IsWired( "A" ) && sink.IsWired( "A" ), "cancel preserves both connections" );
			check.Equal( -1, CircuitEditPreview.RowCount( rows + "\n" ), "incomplete line cannot authorize" );
			check.Equal( -1, CircuitEditPreview.RowCount( new string( 'x', 30001 ) ), "oversized receipt rejected" );
			var many = new List<string>();
			for ( int i = 0; i < 128; ++i ) many.Add( "link" );
			check.Equal( 128, CircuitEditPreview.RowCount( string.Join( "\n", many ) ), "full receipt accepted" );
			many.Add( "extra" );
			check.Equal( -1, CircuitEditPreview.RowCount( string.Join( "\n", many ) ), "never truncate extra losses" );
			check.True( preview.Update( gate, "gate.and", null, 1 ) && !preview.Removes, "settings only" );
			check.True( !preview.Update( gate, "input.button", null, 1 ), "cannot cross tool families" );
			var magnet = rig.Spawn( "physics.magnet" );
			check.True( preview.Update( magnet, "physics.magnet", "{\"Multiple\":true}", 1 ) && preview.Removes, "magnet mode warns" );
			check.True( preview.Update( magnet, "physics.magnet", "{\"Strength\":10}", 1 ) && !preview.Removes, "magnet strength preserves" );
			return check.Result();
		}
		finally
		{
			sheet.Delete( true );
			rig.Dispose();
		}
	}
}
