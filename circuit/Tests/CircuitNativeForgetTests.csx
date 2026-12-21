/// <summary>Availability and host removal must agree even when only a native partner carries the input stamp.</summary>
public static class CircuitNativeForgetTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || !Connection.Local.IsHost || Connection.All.Count() != 1 )
			return "requires disposable solo host";
		var check = new CircuitCheck();
		var roots = new List<GameObject>();
		var links = new List<GameObject>();
		var tokens = CircuitSystem.State().UndoTokens;
		var before = tokens.Count;
		var registered = CircuitWireRegistry.State().Ids.Count;
		var group = 15481;
		if ( tokens.TokenFor( Connection.Local.Id, group ) is not null ) return "fixture group already in use";
		try
		{
			var gate = (CircuitAndGate)Spawn( roots, "gate.and" );
			var drive = (CircuitNotGate)Spawn( roots, "gate.not" );
			var left = (CircuitNotGate)Spawn( roots, "gate.not" );
			var right = (CircuitNotGate)Spawn( roots, "gate.not" );
			var high = (CircuitNotGate)Spawn( roots, "gate.not" );
			drive.RunEvaluate();
			foreach ( var input in new[] { "A", "B" } )
			{
				var result = CircuitWiring.Link( new CircuitLinkRequest
				{
					Caller = Connection.Local, Group = group, Source = drive, Output = "Out", Target = gate, Input = input
				} );
				if ( !result.Ok ) return "Circuit setup " + input + " " + result.Reason;
				if ( result.New ) roots.Add( result.Object );
			}
			var a = gate.WireInto( "A" );
			var b = gate.WireInto( "B" );
			gate.RunEvaluate();
			check.True( a is not null && b is not null && gate.Slots == 3 && gate.Output( "Out" ).IsOn, "A and B wired high" );

			var c = Pair( links, left, gate, "C" );
			left.Out.Emit( left, true );
			check.True( gate.C && gate.Slots == 7 && !gate.IsWired( "C" ), "native C received outside Circuit wires" );
			Protected( check, gate, "C", "direct C" );

			var h = Pair( links, high, gate, "H" );
			high.Out.Emit( high, true );
			check.True( gate.H && gate.Slots == 135 && gate.Ports.FindInput( "H" ) is not null &&
				gate.Ports.FindInput( "G" ) is null, "sparse native H does not activate intervening slots" );
			Protected( check, gate, "H", "sparse H" );

			// Model a partially replicated pair. The target-side carrier has no input stamp.
			var local = h.Body.GetComponent<ManualLink>( true );
			local.SignalInputId = "";
			h.SignalInputId = "h";
			h.Enabled = false;
			try
			{
				check.True( !h.Active && local.Body == h.GameObject, "only disabled partner names lowercase h" );
				Protected( check, gate, "H", "case-insensitive disabled partner" );
			}
			finally
			{
				h.SignalInputId = "H";
				local.SignalInputId = "H";
				h.Enabled = true;
			}

			var other = Pair( links, right, gate, "C" );
			right.Out.Emit( right, true );
			Disconnect( check, links, gate, c, left, "C", "first C" );
			check.True( Kept( other, right, gate, "C" ) && Kept( h, high, gate, "H" ), "second C and H pairs survive first disconnect" );
			Wired( check, gate, a, b, "first C" );
			Protected( check, gate, "C", "second C remains" );
			right.Out.Emit( right, true );
			check.True( gate.C && gate.H, "remaining producers still deliver" );
			Disconnect( check, links, gate, other, right, "C", "last C" );
			check.True( Kept( h, high, gate, "H" ), "sparse H pair survives last C disconnect" );
			Wired( check, gate, a, b, "last C" );
			gate.RunEvaluate();
			check.True( !gate.C && gate.H && gate.Slots == 135 && !gate.Output( "Out" ).IsOn,
				"last C disconnect leaves an active false interlock" );
			check.True( gate.CanForget( "C" ) && gate.Forget( "C" ), "explicitly remove disconnected C" );
			gate.RunEvaluate();
			check.True( gate.Slots == 131 && !gate.CanForget( "C" ) && gate.H && gate.Output( "Out" ).IsOn,
				"removing C keeps live H and restores AND" );
			Protected( check, gate, "H", "H across C gap" );
			Disconnect( check, links, gate, h, high, "H", "last H" );
			Wired( check, gate, a, b, "last H" );
			gate.RunEvaluate();
			check.True( !gate.H && gate.Slots == 131 && !gate.Output( "Out" ).IsOn && gate.CanForget( "H" ),
				"H remains active low after disconnect" );
			check.True( gate.Forget( "H" ) && !gate.CanForget( "H" ) && gate.Slots == 3, "explicitly remove H" );
			gate.RunEvaluate();
			check.True( gate.Output( "Out" ).IsOn && gate.Wires.Count == 2 && gate.WireInto( "A" ) == a &&
				gate.WireInto( "B" ) == b && a.IsLive && b.IsLive, "original Circuit wires survive both removals" );
		}
		finally
		{
			foreach ( var link in links )
				if ( link.IsValid() && !link.IsDestroyed ) link.DestroyImmediate();
			var token = tokens.TokenFor( Connection.Local.Id, group );
			if ( token.IsValid() && roots.Contains( token.GameObject ) ) token.RemoveWires();
			for ( int i = roots.Count - 1; i >= 0; i-- )
				if ( roots[i].IsValid() && !roots[i].IsDestroyed ) roots[i].DestroyImmediate();
			CircuitSystem.Prune();
		}
		// A pre-existing queue lazily skips retired tokens behind its head.
		check.True( (before != 0 || tokens.Count == 0) && tokens.TokenFor( Connection.Local.Id, group ) is null, "undo group retired" );
		check.Equal( registered, CircuitWireRegistry.State().Ids.Count, "component registry restored" );
		check.True( !links.Any( x => x.IsValid() && !x.IsDestroyed ) && !roots.Any( x => x.IsValid() && !x.IsDestroyed ),
			"fixture roots and carriers retired" );
		return check.Result();
	}

	static CircuitComponent Spawn( List<GameObject> roots, string id )
	{
		var go = new GameObject( true, "circuit_test_native_forget" );
		roots.Add( go );
		var part = CircuitCatalog.Find( id ).Create( go );
		part.CatalogId = id;
		return part;
	}

	static ManualLink Pair( List<GameObject> links, CircuitNotGate source, CircuitAndGate gate, string input )
	{
		var from = new GameObject( source.GameObject, true, "link" );
		links.Add( from );
		var to = new GameObject( gate.GameObject, true, "link" );
		links.Add( to );
		var a = from.AddComponent<ManualLink>();
		var b = to.AddComponent<ManualLink>();
		a.Body = to;
		b.Body = from;
		foreach ( var link in new[] { a, b } )
		{
			link.SignalSource = source;
			link.SignalOutputId = "Out";
			link.SignalTarget = gate;
			link.SignalInputId = input;
		}
		source.Out.Connections.Add( new SignalConnection { Target = gate, Input = input } );
		return a;
	}

	static void Protected( CircuitCheck check, CircuitAndGate gate, string id, string label )
	{
		var slots = gate.Slots;
		check.True( !gate.CanForget( id ), label + " cannot offer removal" );
		check.True( !gate.Forget( id ) && gate.Slots == slots, label + " refuses host removal without changing slots" );
	}

	static void Wired( CircuitCheck check, CircuitAndGate gate, CircuitWire a, CircuitWire b, string label )
	{
		check.True( gate.Wires.Count == 2 && a is not null && b is not null && a.IsLive && b.IsLive &&
			gate.WireInto( "A" ) == a && gate.WireInto( "B" ) == b && gate.A && gate.B, label + " retains both high Circuit inputs" );
	}

	static bool Kept( ManualLink carrier, CircuitNotGate source, CircuitAndGate gate, string input )
	{
		if ( !carrier.IsValid() || !carrier.Body.IsValid() || carrier.Body.IsDestroyed ) return false;
		var local = carrier.Body.GetComponent<ManualLink>( true );
		return local.IsValid() && local.Body == carrier.GameObject && local.GameObject.Parent == gate.GameObject &&
			carrier.GameObject.Parent == source.GameObject && carrier.SignalSource == source && local.SignalSource == source &&
			carrier.SignalTarget == gate && local.SignalTarget == gate && carrier.SignalInputId == input &&
			local.SignalInputId == input && carrier.SignalOutputId == "Out" && local.SignalOutputId == "Out" &&
			source.Out.Connections.Count == 1 && source.Out.Connections[0].Target == gate && source.Out.Connections[0].Input == input;
	}

	static void Disconnect( CircuitCheck check, List<GameObject> links, CircuitAndGate gate,
		ManualLink carrier, CircuitNotGate source, string input, string label )
	{
		if ( !Kept( carrier, source, gate, input ) || !links.Contains( carrier.GameObject ) || !links.Contains( carrier.Body ) )
		{
			check.True( false, label + " requires an intact fixture pair" );
			return;
		}

		// ManualLink.OnDestroy queues its reciprocal root for deferred destruction.
		// Retire the gate end first so the synchronous gate query sees a settled subtree.
		var remote = carrier.GameObject;
		var local = carrier.Body;
		local.DestroyImmediate();
		check.True( source.Out.Connections.Count == 0 && (!local.IsValid() || local.IsDestroyed) &&
			(!remote.IsValid() || remote.IsDestroyed), label + " retires the exact signal row and both carriers" );
		check.True( !gate.GameObject.Root.GetComponentsInChildren<ManualLink>( true, true )
			.Any( x => x.IsValid() && x.GameObject == local ), label + " leaves no gate-side carrier" );
	}
}
