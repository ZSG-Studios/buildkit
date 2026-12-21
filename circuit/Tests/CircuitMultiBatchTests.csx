public static class CircuitMultiBatchTests
{
	const int BatchGroup = -121076;
	const int SeedGroup = -121077;

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null ) return "Multi-target batch needs a local host";
		var check = new CircuitCheck();
		var roots = new List<GameObject>();
		var tokens = new List<GameObject>();
		var undo = CircuitSystem.State().UndoTokens;
		var linkRate = CircuitLimits.Links();
		if ( undo.TokenFor( caller.Id, BatchGroup ) is not null || undo.TokenFor( caller.Id, SeedGroup ) is not null )
			return "Multi-target batch fixture groups already in use";
		try
		{
			// The disposable suite can run several batch cases at the same simulated instant.
			linkRate.Clear();
			var source = Part( roots, "comms.plug", caller );
			var prior = Part( roots, "input.constant", caller );
			var targets = new CircuitComponent[4];
			for ( var i = 0; i < targets.Length; i++ ) targets[i] = Part( roots, "comms.socket", caller );
			var fourth = targets[3];
			var seed = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = caller, Source = prior, Output = "Out", Target = fourth, Input = "D", Group = SeedGroup,
				WirePaint = 3
			} );
			if ( seed.Object.IsValid() ) tokens.Add( seed.Object );
			var original = fourth.WireInto( "D" );
			if ( !seed.Ok || original is null ) return "Could not seed fourth target D";

			var preview = Preview( check, source, targets );
			var rows = preview.Rows();
			if ( rows.Count != 4 ) return check.Result();
			check.True( rows[3].Selected.Count == 3 && !rows[3].Selected.Contains( "D" ), "occupied fourth input skipped" );
			rows[3].Toggle( "D" );
			check.Equal( 16, preview.TotalSelected(), "explicit replacement selects all sixteen inputs" );
			var stale = Request( caller, source, rows );
			var endpointText = fourth.WireEnds;
			if ( !CircuitCableView.SetVisibility( fourth, "D", CircuitCableView.Snapshot( fourth ), true ) )
				return "Could not change fourth target visibility";
			check.True( rows[0].Current() && rows[1].Current() && rows[2].Current() && !rows[3].Current() &&
				!preview.AllCurrent() && fourth.WireEnds == endpointText, "only the fourth revision invalidates the batch" );
			Reject( check, stale, targets, tokens, "stale fourth row", "circuit.refuse.stale_preview" );
			check.True( fourth.WireInto( "D" ) == original && original.Route?.Visible == true,
				"stale batch preserves the later visibility edit and wire identity" );

			preview = Preview( check, source, targets );
			rows = preview.Rows();
			if ( rows.Count != 4 ) return check.Result();
			rows[3].Toggle( "D" );

			var duplicate = Request( caller, source, rows );
			duplicate.Batches[3] = duplicate.Batches[0];
			Reject( check, duplicate, targets, tokens, "duplicate fourth target", null );

			var badPort = Request( caller, source, rows );
			badPort.Batches[3].Inputs = new[] { "A", "B", "C", "Missing" };
			Reject( check, badPort, targets, tokens, "invalid final port on fourth target", "circuit.refuse.no_port" );

			var nested = Request( caller, source, rows );
			nested.Batches[3].Batches = new[] { nested.Batches[0] };
			Reject( check, nested, targets, tokens, "nested fourth row", null );

			AggregateLimit( check, roots, tokens, caller );

			var before = undo.TrackedObjects;
			var applied = CircuitWiring.Batch( Request( caller, source, rows ) );
			if ( applied.Object.IsValid() ) tokens.Add( applied.Object );
			check.True( applied.Ok && applied.New && applied.Object.IsValid(),
				"fresh four-target batch admitted: " + applied.Reason );
			if ( !applied.Ok || !applied.Object.IsValid() ) return check.Result();
			var token = applied.Object.GetComponent<CircuitWireUndoToken>( true );
			check.True( token.IsValid() && token.OwnerId == caller.Id && token.Group == BatchGroup &&
				undo.TokenFor( caller.Id, BatchGroup ) == token && undo.TrackedObjects == before + 1,
				"one token for the four-target operation" );
			if ( token.IsValid() ) check.Equal( 16, token.Records.Count, "one undo record per applied input" );
			for ( var i = 0; i < targets.Length; i++ )
			{
				var target = targets[i];
				check.Equal( 4, target.Wires.Count, "four committed links on target " + i );
				foreach ( var id in new[] { "A", "B", "C", "D" } )
				{
					var wire = target.WireInto( id );
					check.True( wire?.Source == source && wire.Output == "Out" + id && wire.Route?.Paint == 5,
						"matched and painted wire " + i + "/" + id );
				}
			}
		}
		finally
		{
			linkRate.Clear();
			foreach ( var token in tokens )
				if ( token.IsValid() ) token.DestroyImmediate();
			foreach ( var root in roots )
				if ( root.IsValid() ) root.DestroyImmediate();
		}
		return check.Result();
	}

	static CircuitComponent Part( List<GameObject> roots, string id, Connection caller )
	{
		var root = new GameObject( false, "circuit_multi_batch_test_" + id );
		roots.Add( root );
		Ownable.Set( root, caller );
		var part = CircuitCatalog.Find( id ).Create( root );
		part.CatalogId = id;
		root.Enabled = true;
		return part;
	}

	static CircuitBatch Preview( CircuitCheck check, CircuitComponent source, CircuitComponent[] targets )
	{
		var preview = new CircuitBatch { Source = source };
		preview.Preview( targets[0], false );
		for ( var i = 1; i < targets.Length; i++ )
			check.True( preview.AddTarget( targets[i] ), "collect target " + i );
		var rows = preview.Rows();
		check.True( rows.Count == 4 && preview.AllCurrent(), "four current rows" );
		for ( var i = 0; i < rows.Count && i < targets.Length; i++ )
			check.True( rows[i].Target == targets[i], "row target order " + i );
		return preview;
	}

	static CircuitLinkRequest Request( Connection caller, CircuitComponent source, List<CircuitBatch> rows )
	{
		return new CircuitLinkRequest
		{
			Caller = caller, Source = source, Group = BatchGroup, WirePaint = 5,
			Batches = rows.Select( row => new CircuitLinkRequest
			{
				Target = row.Target, Inputs = row.Selected.ToArray(), Preview = row.Ends
			} ).ToArray()
		};
	}

	static void Reject( CircuitCheck check, CircuitLinkRequest request, CircuitComponent[] targets,
		List<GameObject> tokens, string title, string reason )
	{
		var undo = CircuitSystem.State().UndoTokens;
		var before = undo.TrackedObjects;
		var linkRate = CircuitLimits.Links();
		var charges = linkRate.Count( request.Caller.Id );
		var snapshots = targets.Select( target => CircuitCableView.Snapshot( target ) ).ToArray();
		var paints = targets.Select( target => target.WirePaints ).ToArray();
		var counts = targets.Select( target => target.Wires.Count ).ToArray();
		var result = CircuitWiring.Batch( request );
		if ( result.Object.IsValid() ) tokens.Add( result.Object );
		check.True( !result.Ok && !result.New && result.Object is null &&
			(reason is null || result.Reason == reason), title + " refused: " + result.Reason );
		check.True( undo.TrackedObjects == before && undo.TokenFor( request.Caller.Id, request.Group ) is null,
			title + " allocated no undo token" );
		check.Equal( charges, linkRate.Count( request.Caller.Id ), title + " consumed no link-rate charges" );
		for ( var i = 0; i < targets.Length; i++ )
			check.True( snapshots[i] == CircuitCableView.Snapshot( targets[i] ) && paints[i] == targets[i].WirePaints &&
				counts[i] == targets[i].Wires.Count, title + " left target " + i + " untouched" );
	}

	static void AggregateLimit( CircuitCheck check, List<GameObject> roots, List<GameObject> tokens, Connection caller )
	{
		var source = PortBank( roots, caller );
		var targets = new CircuitComponent[4];
		var rows = new List<CircuitBatch>();
		for ( var i = 0; i < targets.Length; i++ )
		{
			targets[i] = PortBank( roots, caller );
			var row = new CircuitBatch { Source = source };
			row.Preview( targets[i], false );
			check.Equal( 17, row.Selected.Count, "valid distinct aggregate input names " + i );
			if ( i != 3 ) row.Selected.Remove( "P16" );
			foreach ( var input in row.Selected )
				check.Equal( null, CircuitWiring.Check( source, "Out" + input, targets[i], input ),
					"aggregate link valid on its own " + i + "/" + input );
			rows.Add( row );
		}
		check.Equal( 65, rows.Sum( row => row.Selected.Count ), "one over aggregate selection cap" );
		Reject( check, Request( caller, source, rows ), targets, tokens, "65 valid inputs across four targets",
			"circuit.refuse.stale_preview" );
	}

	static CircuitComponent PortBank( List<GameObject> roots, Connection caller )
	{
		var root = new GameObject( false, "circuit_multi_batch_port_bank" );
		roots.Add( root );
		Ownable.Set( root, caller );
		var component = root.AddComponent<CircuitMultiBatchTestPorts>();
		root.Enabled = true;
		return component;
	}
}

public sealed class CircuitMultiBatchTestPorts : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		for ( var i = 0; i < 17; i++ )
		{
			ports.Input( "P" + i, CircuitType.Number );
			ports.Output( "OutP" + i, CircuitType.Number );
		}
	}
}
