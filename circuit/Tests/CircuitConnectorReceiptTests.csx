using Sandbox.UI;

/// <summary>Exercise the client receipt boundary and real collapsed settings sheet, without committing the edit.</summary>
public static class CircuitConnectorReceiptTests
{
	static List<Label> Labels( Panel sheet, string style ) =>
		sheet.Descendants.OfType<Label>().Where( x => x.HasClass( style ) ).ToList();

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var place = new CircuitPlacer( false );
		place.Choose( "comms.socket" );
		place.Editing = true;
		var sheet = new CircuitCatalogSheet( place, true );
		try
		{
			var plug = rig.Spawn( "comms.plug" );
			var sink = rig.Spawn( "gate.add", Vector3.Left * 96f );
			var preview = place.Preview;
			check.True( preview.Update( plug, place.Entry, place.Settings, place.TvScale ) && preview.Removes,
				"Plug to Socket requires confirmation" );
			var row = $"comms.plug [{plug.GameObject.Id}].OutA → gate.add [{sink.GameObject.Id}].A";
			foreach ( var kind in new[] { 0, 1, 2 } )
				Show( check, place, sheet, plug, "", kind );

			check.Equal( null, rig.Wire( plug, "OutA", sink, "A" ), "link OutA to Add" );
			CircuitSystem.Step( 0 );
			var wire = sink.WireInto( "A" );
			check.True( wire is not null && wire.IsLive && wire.Source == plug, "live source wire" );
			preview.Update( plug, place.Entry, place.Settings, place.TvScale );
			foreach ( var kind in new[] { 0, 1, 2 } )
				Show( check, place, sheet, plug, row, kind );

			var packed = CircuitEditPreview.PackLoss( row, 2 );
			var now = Math.Floor( Time.NowDouble );
			var timed = preview.Press( now );
			check.True( preview.Receive( timed, packed, now + 5.75 ) && preview.WaitingAt( now + 5.99 ) &&
				!preview.WaitingAt( now + 6 ), "pair receipt expires six seconds from request" );
			var next = preview.Press( now + 6 );
			check.True( next != timed && next != Guid.Empty && !preview.Receive( next, packed, now + 12 ),
				"expired receipt cannot confirm and late reply is rejected" );
			var expired = preview.Press( now - 7 );
			check.True( preview.Receive( expired, packed, now - 6.5 ) && !preview.Waiting &&
				preview.LossRows is null, "expired pair receipt is hidden at the current time" );
			sheet.ShowConnections( plug );
			check.True( Labels( sheet, "loss-pending" ).Count == 1 && Labels( sheet, "loss-pair" ).Count == 0 &&
				Labels( sheet, "loss-weld" ).Count == 0 && Labels( sheet, "loss-row" ).Count == 0,
				"expired sheet shows only the pending state" );

			Limits( check, preview, plug );
			var nonce = preview.Press();
			check.True( preview.Receive( nonce, packed ), "armed before cancellation" );
			sheet.ShowConnections( plug );
			check.Equal( 1, Labels( sheet, "loss-row" ).Count, "wired row before cancel" );
			place.Editing = false;
			sheet.ShowConnections( plug );
			check.True( !preview.Waiting && preview.LossRows is null && !preview.Receive( nonce, packed ),
				"cancel clears receipt and rejects delayed response" );
			check.True( Labels( sheet, "loss-row" ).Count == 0 && Labels( sheet, "loss-pair" ).Count == 0 &&
				Labels( sheet, "loss-weld" ).Count == 0 && Labels( sheet, "loss-pending" ).Count == 0, "cancel clears warnings" );
			check.True( wire is not null && wire.IsLive && sink.WireInto( "A" ) == wire && plug.CatalogId == "comms.plug",
				"receipt and cancellation leave the source and wire intact" );
			return check.Result();
		}
		finally
		{
			place.Editing = false;
			sheet.Delete( true );
			rig.Dispose();
		}
	}

	// Independent circuit.lang expectations for a mount without the current phrases.
	static string Authored( string phrase )
	{
		switch ( phrase )
		{
			case "#circuit.edit.none": return "No connections to remove. Press primary fire again to confirm the change.";
			case "#circuit.edit.no_wires": return "No wires to remove. Press primary fire again to confirm.";
			case "#circuit.edit.pair": return "The Plug and Socket will disconnect.";
			case "#circuit.edit.weld": return "The pairing weld will be removed.";
			default: return null;
		}
	}

	static void Notice( CircuitCheck check, Panel sheet, string style, string phrase, string label )
	{
		var found = Labels( sheet, style );
		check.Equal( phrase is null ? 0 : 1, found.Count, label + " " + style );
		if ( phrase is null || found.Count != 1 ) return;
		var expected = new Label();
		try
		{
			expected.Text = phrase;
			var text = expected.Text;
			if ( text == phrase || text == phrase.Substring( 1 ) ) text = Authored( phrase );
			check.True( !string.IsNullOrWhiteSpace( text ), label + " missing expectation for " + phrase );
			check.Equal( text, found[0].Text, label + " " + phrase );
		}
		finally { expected.Delete( true ); }
	}

	static void Show( CircuitCheck check, CircuitPlacer place, CircuitCatalogSheet sheet,
		CircuitComponent plug, string rows, int kind )
	{
		var count = rows.Length == 0 ? 0 : 1;
		var label = $"kind={kind} wires={count}";
		var preview = place.Preview;
		var packed = CircuitEditPreview.PackLoss( rows, kind );
		if ( kind == 0 ) check.Equal( rows, packed, label + " unchanged wire payload" );
		else check.Equal( (kind == 1 ? "!1:" : "!2:") + rows, packed, label + " flag only, no peer metadata" );
		check.Equal( kind, CircuitEditPreview.PairKind( packed ), label + " pair kind" );
		check.Equal( rows, CircuitEditPreview.WireRows( packed ), label + " only original wire rows" );
		check.Equal( count, CircuitEditPreview.RowCount( packed ), label + " wire count" );
		var nonce = preview.Press();
		sheet.ShowConnections( plug );
		check.True( Labels( sheet, "loss-pending" ).Count == 1 && Labels( sheet, "loss-pair" ).Count == 0 &&
			Labels( sheet, "loss-weld" ).Count == 0 && Labels( sheet, "loss-row" ).Count == 0, label + " pending" );
		check.True( !preview.Receive( Guid.NewGuid(), packed ) && !preview.Waiting, label + " wrong nonce" );
		check.True( preview.Receive( nonce, packed ) && preview.Waiting, label + " received" );
		sheet.ShowConnections( plug );
		check.Equal( "−" + count + "  ·  comms.plug → comms.socket", preview.Summary, label + " summary excludes pair" );
		check.Equal( 0, Labels( sheet, "loss-pending" ).Count, label + " resolved" );
		Notice( check, sheet, "loss-pair", kind > 0 ? "#circuit.edit.pair" : null, label );
		Notice( check, sheet, "loss-weld", kind == 2 ? "#circuit.edit.weld" : null, label );
		Notice( check, sheet, "loss-empty", count > 0 ? null : kind == 0 ? "#circuit.edit.none" : "#circuit.edit.no_wires", label );
		var visible = Labels( sheet, "loss-row" );
		check.Equal( count, visible.Count, label + " sheet wire rows" );
		if ( count == 1 && visible.Count == 1 )
		{
			check.Equal( rows, visible[0].UserData, label + " original row only" );
			check.Equal( CircuitLossLabels.Format( rows )[0], visible[0].Text, label + " unchanged compact endpoints" );
		}
		check.True( preview.Press() == nonce && !preview.Waiting && !preview.Receive( nonce, packed ), label + " single use" );
	}

	static void Limits( CircuitCheck check, CircuitEditPreview preview, CircuitComponent plug )
	{
		var lines = new List<string>();
		for ( int i = 0; i < 128; i++ )
			lines.Add( $"comms.plug [{plug.GameObject.Id}].OutA → gate.add [{Guid.NewGuid()}].A" );
		var rows = string.Join( "\n", lines );
		var full = CircuitEditPreview.PackLoss( rows, 2 );
		check.True( CircuitEditPreview.RowCount( full ) == 128 && CircuitEditPreview.WireRows( full ) == rows &&
			preview.Receive( preview.Press(), full ) && preview.Waiting, "pair and weld use no wire slots" );
		preview.Press();
		var max = new string( 'a', 30000 );
		var limit = CircuitEditPreview.PackLoss( max, 1 );
		check.True( CircuitEditPreview.WireRows( limit ) == max && CircuitEditPreview.RowCount( limit ) == 1 &&
			preview.Receive( preview.Press(), limit ), "pair header outside 30000 wire character allowance" );
		preview.Press();
		check.True( CircuitEditPreview.PackLoss( rows + "\n" + lines[0], 2 ) is null &&
			CircuitEditPreview.PackLoss( max + "a", 1 ) is null && CircuitEditPreview.PackLoss( null, 0 ) is null &&
			CircuitEditPreview.PackLoss( "", -1 ) is null && CircuitEditPreview.PackLoss( "", 3 ) is null,
			"invalid pair kind and over-budget input refused" );
		foreach ( var bad in new[] { null, "!0:", "!3:", "!2", "!1:!2:", "!2:\n", full + "\n" + lines[0], limit + "a" } )
		{
			check.True( CircuitEditPreview.PairKind( bad ) == -1 && CircuitEditPreview.WireRows( bad ) is null &&
				CircuitEditPreview.RowCount( bad ) == -1, "malformed receipt fails closed" );
			var nonce = preview.Press();
			check.True( nonce != Guid.Empty && !preview.Receive( nonce, bad ) && !preview.Waiting &&
				preview.LossRows is null && !preview.Receive( nonce, full ), "invalid receipt consumes pending request" );
		}
	}
}
