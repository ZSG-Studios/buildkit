using Sandbox.UI;

/// <summary>Read the real Gate sheet across native-only link changes on one target.</summary>
public static class CircuitNativeForgetSheetTests
{
	static ManualLink ConnectNative( CircuitNotGate source, CircuitMultiGate target )
	{
		var sourceLink = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var targetLink = new GameObject( target.GameObject, true, "link" ).AddComponent<ManualLink>();
		sourceLink.Body = targetLink.GameObject;
		targetLink.Body = sourceLink.GameObject;

		foreach ( var link in new[] { sourceLink, targetLink } )
		{
			link.SignalSource = source;
			link.SignalOutputId = "Out";
			link.SignalTarget = target;
			link.SignalInputId = "C";
		}
		source.Out.Connections.Add( new SignalConnection { Target = target, Input = "C" } );
		source.Out.Emit( source, true );
		return sourceLink;
	}

	static void ExpectRows( CircuitCheck check, CircuitCatalogSheet sheet, CircuitMultiGate gate, bool canForgetC, string phase )
	{
		sheet.ShowConnections( gate );
		var rows = sheet.Descendants.Where( panel => panel.HasClass( "part-forget" ) ).ToList();
		check.Equal( canForgetC ? 1 : 0, rows.Count, phase + " Forget row count" );
		if ( canForgetC && rows.Count == 1 )
		{
			var labels = rows[0].Descendants.OfType<Label>().Select( label => label.Text ).ToList();
			check.True( labels.Contains( "C" ), phase + " only C offers Forget" );
		}
	}

	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 )
			return "requires disposable solo host";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var place = new CircuitPlacer( true );
		place.Choose( "gate.and" );
		var sheet = new CircuitCatalogSheet( place, true );
		try
		{
			CircuitLimits.Links().Clear();
			// Start this case on a normal tick before native rows exist, so EmitNative cannot replay them.
			rig.Run( 1, 0.02f );
			var gate = (CircuitMultiGate)rig.Spawn( "gate.and" );
			var circuit = (CircuitConstant)rig.Spawn( "input.constant" );
			var native = (CircuitNotGate)rig.Spawn( "gate.not" );

			var linkA = rig.Wire( circuit, "Out", gate, "A" );
			var linkB = rig.Wire( circuit, "Out", gate, "B" );
			check.True( linkA is null && linkB is null && gate.Ports.FindInput( "C" ) is not null,
				"A and B have Circuit wires and expose C" );
			var first = ConnectNative( native, gate );
			var firstCarrier = first.GameObject;
			var firstPartner = first.Body;
			check.True( gate.Input( "C" )?.IsOn == true && !gate.IsWired( "C" ), "native C receives true without a Circuit wire" );
			native.Out.Emit( native, false );
			check.True( gate.Input( "C" )?.IsOn == false && native.Out.Connections.Count == 1, "native C remains linked at false" );

			check.Equal( null, rig.Wire( circuit, "Out", gate, "D" ), "connect Circuit wire on expanded D" );
			var a = gate.WireInto( "A" );
			var b = gate.WireInto( "B" );
			var d = gate.WireInto( "D" );
			var ends = gate.WireEnds;
			var slots = gate.Slots;
			check.True( a is not null && b is not null && d is not null && !string.IsNullOrEmpty( ends ) &&
				slots == 15 && gate.Ports.FindInput( "E" ) is not null && !gate.IsWired( "E" ),
				"active A–D with spare E and published Circuit endpoints" );
			ExpectRows( check, sheet, gate, false, "linked native C, linked Circuit D and spare E" );

			check.Equal( null, CircuitNativeReset.Commit( native, Connection.Local, CircuitNativeReset.Signature( native ) ),
				"disconnect the isolated native sender through the host" );
			var removed = !first.IsValid() && !firstCarrier.IsValid() && native.Out.Connections.Count == 0;
			check.True( removed, "host removed the source carrier and native C signal row" );
			check.True( !firstPartner.IsValid() || firstPartner.IsDestroyed, "host retired or queued the exact target carrier" );
			// Run is synchronous. Settle only the fixture carrier already queued by Sandbox.
			if ( removed && firstPartner.IsValid() && firstPartner.IsDestroyed )
				firstPartner.DestroyImmediate();
			var remainingC = gate.GameObject.GetComponentsInChildren<ManualLink>( true, true ).Any( link =>
				link.SignalSource == native && link.SignalTarget == gate && link.SignalInputId == "C" );
			check.True( !firstPartner.IsValid() && !remainingC,
				"both fixture carriers are gone before the disconnected sheet read" );
			check.True( gate.Slots == slots && gate.WireEnds == ends &&
				gate.WireInto( "A" ) == a && gate.WireInto( "B" ) == b && gate.WireInto( "D" ) == d,
				"disconnect preserved the mask, endpoints and exact A, B and D wires" );
			ExpectRows( check, sheet, gate, true, "disconnected C on the same sheet" );

			var second = ConnectNative( native, gate );
			var secondPartner = second.Body.GetComponent<ManualLink>( true );
			check.True( second.IsValid() && secondPartner.IsValid() && secondPartner.Body == second.GameObject &&
				native.Out.Connections.Count == 1 && gate.Input( "C" )?.IsOn == true,
				"a fresh native pair delivered again on C" );
			native.Out.Emit( native, false );
			check.True( gate.Input( "C" )?.IsOn == false, "reconnected C returns to the same false value" );
			check.True( gate.Slots == slots && gate.WireEnds == ends &&
				gate.WireInto( "A" ) == a && gate.WireInto( "B" ) == b && gate.WireInto( "D" ) == d,
				"reconnect preserved the mask, endpoints and exact A, B and D wires" );
			ExpectRows( check, sheet, gate, false, "reconnected C on the same sheet" );
		}
		finally
		{
			sheet.Delete( true );
			rig.Dispose();
			CircuitLimits.Links().Clear();
		}
		return check.Result();
	}
}
