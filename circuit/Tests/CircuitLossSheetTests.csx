using Sandbox.UI;

public static class CircuitLossSheetTests
{
	static int Count( Panel sheet, string style ) =>
		sheet.Descendants.OfType<Label>().Count( x => x.HasClass( style ) );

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
			var gate = rig.Spawn( "gate.and" );
			var other = rig.Spawn( "gate.and" );
			var preview = place.Preview;
			check.True( preview.Update( gate, place.Entry, place.Settings, place.TvScale ), "aim AND" );
			var nonce = preview.Press();
			sheet.ShowConnections( gate );
			check.Equal( 1, Count( sheet, "loss-pending" ), "wait for host even with empty WireEnds" );
			check.Equal( 0, Count( sheet, "loss-row" ), "no speculative losses" );
			var native = $"* Button [{other.GameObject.Id}].Pressed → gate.and [{gate.GameObject.Id}].A";
			check.True( preview.Receive( nonce, native ), "native-only receipt" );
			sheet.ShowConnections( gate );
			var first = sheet.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "loss-row" ) );
			check.Equal( native, first?.UserData, "native row retains the exact authorized host receipt" );
			var caption = first?.Text?.Split( '\n' );
			var ids = caption?.Length == 2 ? caption[1].Split( " → ", StringSplitOptions.None ) : null;
			check.True( caption?.Length == 2 && caption[0].StartsWith( "* Button.Pressed → " ) &&
				caption[0].EndsWith( ".A" ) && caption[0].Contains( "AND" ) &&
				ids?.Length == 2 && ids[0].Length >= 8 && ids[1].Length >= 8 && ids[0] != ids[1] &&
				other.GameObject.Id.ToString( "N" ).StartsWith( ids[0], StringComparison.Ordinal ) &&
				gate.GameObject.Id.ToString( "N" ).StartsWith( ids[1], StringComparison.Ordinal ),
				"native label shows endpoint names, original ports and both short identities" );
			sheet.ShowConnections( gate );
			check.True( first is not null && sheet.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "loss-row" ) ) == first, "stable receipt preserves rows" );
			sheet.ShowConnections( other );
			check.Equal( 0, Count( sheet, "loss-row" ), "receipt cannot follow aim to an identical gate" );
			check.Equal( 1, Count( sheet, "loss-pending" ), "other target requires a new preview" );
			check.True( preview.Waiting, "sheet cannot mutate tool confirmation" );
			preview.Press();
			sheet.ShowConnections( gate );
			check.Equal( 1, Count( sheet, "loss-pending" ), "consumption invalidates cached rows" );
			check.True( preview.Receive( preview.Press(), "" ), "authorized empty receipt" );
			sheet.ShowConnections( gate );
			check.Equal( 1, Count( sheet, "loss-empty" ), "zero differs from pending" );
			check.Equal( 0, Count( sheet, "loss-row" ), "zero has no loss row" );
			check.Equal( 0, Count( sheet, "loss-pending" ), "no pending hint after zero" );

			preview.Clear();
			gate.WireEnds = $"out:Out={other.GameObject.Id}/A";
			preview.Update( gate, place.Entry, place.Settings, place.TvScale );
			sheet.ShowConnections( gate );
			check.Equal( 1, Count( sheet, "port-link" ), "only proposed ports before receipt" );
			var lines = new List<string>();
			for ( int i = 0; i < 128; i++ )
				lines.Add( $"gate.and [{gate.GameObject.Id}].Out → gate.not [{Guid.NewGuid()}].A" );
			var receipt = string.Join( "\n", lines );
			check.True( preview.Receive( preview.Press(), receipt ), "complete 128-row receipt" );
			sheet.ShowConnections( gate );
			var rows = sheet.Descendants.OfType<Label>().Where( x => x.HasClass( "loss-row" ) ).ToList();
			check.Equal( lines.Count, rows.Count, "receipt replaces short local list" );
			var visible = CircuitLossLabels.Format( receipt );
			check.Equal( lines.Count, visible.Count, "formatter returns one visible label per host row" );
			if ( rows.Count == lines.Count && visible.Count == lines.Count )
			{
				for ( int i = 0; i < lines.Count; i++ )
				{
					check.Equal( lines[i], rows[i].UserData, $"row {i} retains full endpoint text in order" );
					check.Equal( visible[i], rows[i].Text, $"row {i} uses the compact display" );
				}
			}
			gate.WireRevision++;
			sheet.ShowConnections( gate );
			check.Equal( 0, Count( sheet, "loss-row" ), "revision alone invalidates a receipt" );
			place.Editing = false;
			sheet.ShowConnections( gate );
			check.Equal( 0, Count( sheet, "loss-pending" ), "no prompt after cancellation" );
			check.Equal( 1, Count( sheet, "port-link" ), "normal connected view restored" );
			return check.Result();
		}
		finally
		{
			sheet.Delete( true );
			rig.Dispose();
		}
	}
}
