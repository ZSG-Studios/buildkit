/// <summary>Output-first selectors store their only data wire on the destination. An area copy
/// can omit that destination while keeping the selector and its routed control signal.</summary>
public static class ModernPeerPasteTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -3 );
		try
		{
			var source = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Zero, "peer_control" );
			var branch = (CircuitIfGate)rig.Circuit( "gate.if", Vector3.Left * 96f, "peer_branch" );
			var select = (CircuitSelectGate)rig.Circuit( "gate.select", Vector3.Right * 96f, "peer_select" );
			var inside = rig.Circuit( "display.text_screen", Vector3.Forward * 96f, "peer_inside" );
			var outside = rig.Circuit( "display.text_screen", Vector3.Left * 280f, "peer_outside" );
			var support = rig.Prop( -Vector3.Forward * 96f, "peer_support" );
			source.Value = 1;
			CircuitSystem.Step( 0 );
			check.Equal( null, rig.Wire( branch, "Out", outside, "Text" ), "bind If through omitted destination" );
			check.Equal( null, rig.Wire( select, "Out", inside, "Text" ), "bind Select through included destination" );
			check.Equal( null, rig.Wire( source, "Out", select, "Index" ), "Select control" );
			var offset = new Vector3( 3f, 4f, 5f );
			var path = new CircuitRoute { Paint = 3, Visible = true };
			path.Points.Add( new CircuitBend { Anchor = support, Offset = offset } );
			path.Points.Add( new CircuitBend { Anchor = outside.GameObject, Offset = Vector3.Up } );
			var link = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = rig.Caller, Source = source, Output = "Out", Target = branch, Input = "Condition",
				WirePaint = 3, Path = path
			} );
			CircuitSystem.Step( 0 );
			var bound = 1 + (int)CircuitType.String;
			var ready = link.Ok && branch.Binding == bound && select.Binding == bound &&
				branch.Input( "Condition" ).IsOn && outside.WireInto( "Text" )?.Source == branch &&
				inside.WireInto( "Text" )?.Source == select;
			check.True( ready, "both originals bound only through their outputs " + link.Reason );
			if ( !ready ) return check.Result();

			var text = rig.CopyArea( Vector3.Zero, 320f, false );
			check.True( text is not null && rig.LastCount == 5, "exclude only the far screen " + rig.LastReason );
			if ( text is null || rig.LastCount != 5 ) return check.Result();
			var roots = rig.Paste( Vector3.Up * 520f );
			rig.Track( roots );
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			var controller = BuildkitRig.CircuitOn( roots, "peer_control" ) as CircuitConstant;
			var detached = BuildkitRig.CircuitOn( roots, "peer_branch" ) as CircuitIfGate;
			var retained = BuildkitRig.CircuitOn( roots, "peer_select" ) as CircuitSelectGate;
			var sink = BuildkitRig.CircuitOn( roots, "peer_inside" );
			var anchor = BuildkitRig.Named( roots, "peer_support" );
			var complete = roots.Count == 5 && controller.IsValid() && detached.IsValid() && retained.IsValid() &&
				sink.IsValid() && anchor.IsValid() && anchor != support && controller != source && detached != branch &&
				retained != select && sink != inside && !BuildkitRig.Named( roots, "peer_outside" ).IsValid();
			check.True( complete, "independent partial assembly " + rig.LastReason );
			if ( !complete ) return check.Result();

			check.True( retained.Binding == bound && retained.Ports.FindOutput( "Out" ).Type == CircuitType.String &&
				sink.WireInto( "Text" )?.Source == retained && retained.WireInto( "Index" )?.Source == controller,
				"included output consumer retains string inference" );
			check.True( detached.Binding == 0 && detached.Ports.FindOutput( "Out" ).Auto &&
				detached.Ports.FindInput( "Then" ).Auto, "omitted output consumer releases type despite control wire" );
			var control = detached.WireInto( "Condition" );
			check.True( control is not null && control.IsLive && control.Source == controller &&
				detached.Input( "Condition" ).IsOn, "routed control remapped" );
			anchor.WorldPosition += Vector3.Up * 23f;
			var expected = anchor.WorldTransform.PointToWorld( offset );
			var view = detached.GameObject.GetComponent<CircuitCableView>();
			check.True( Remapped( control?.Route, anchor, expected ) && view.IsValid() && view.Paths.Count == 1 &&
				view.Paths[0].Source == controller && Remapped( view.Paths[0].Route, anchor, expected ),
				"signal and visible cable follow the included support and bypass the omitted screen" );
			check.Equal( null, rig.Wire( controller, "Out", detached, "Then" ), "detached copy accepts a numeric type" );
			CircuitSystem.Step( 0 );
			check.True( detached.Binding == 1 + (int)CircuitType.Number && detached.Output( "Out" ).Number == 1 &&
				detached.WireInto( "Condition" ) == control, "rebinding preserves the routed control" );
			check.True( branch.Binding == bound && outside.WireInto( "Text" )?.Source == branch &&
				branch.WireInto( "Condition" )?.Route?.Points.Count == 2 && path.Points[1].Anchor == outside.GameObject,
				"original destination, type and route remain intact" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static bool Remapped( CircuitRoute route, GameObject support, Vector3 expected )
	{
		return route is not null && route.Visible && route.Paint == 3 && route.Points?.Count == 1 &&
			route.Points[0].Anchor == support && (route.Points[0].Resolve( Vector3.Zero ) - expected).Length < 0.05f;
	}
}
