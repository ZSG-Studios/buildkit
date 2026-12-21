public static class CircuitBatchRevisionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = rig.Spawn( "comms.plug" );
			var target = rig.Spawn( "comms.socket" );
			var selector = (CircuitIfGate)rig.Spawn( "gate.if" );
			foreach ( var part in new[] { source, target, selector } ) Ownable.Set( part.GameObject, Connection.Local );
			var bend = new CircuitBend { Anchor = source.GameObject, Offset = Vector3.Up * 5 };
			var path = new CircuitRoute { Paint = 3, Visible = true, Width = 0.6f };
			path.Points.Add( bend );
			var link = new CircuitLinkRequest { Caller = Connection.Local, Source = selector, Output = "Out",
				Target = target, Input = "A", Group = 12760, Path = path };
			check.True( CircuitWiring.Link( link ).Ok && selector.Binding != 0, "output-first binding" );
			var original = target.WireInto( "A" );
			var ends = target.WireEnds;
			var preview = new CircuitBatch { Source = source };
			preview.Preview( target, true );
			check.True( preview.RawEnds == ends && preview.Ends != ends && preview.Current(), "sheet receives plain endpoint text" );
			var request = new CircuitLinkRequest { Caller = Connection.Local, Source = source, Target = target,
				Inputs = preview.Selected.ToArray(), Preview = preview.Ends, Group = 12762, WirePaint = 5 };
			link.Group = 12761;
			check.True( CircuitWiring.Link( link ).Ok && target.WireEnds == ends && original != target.WireInto( "A" ),
				"same ports and path, new wire" );
			var replacement = target.WireInto( "A" );
			check.True( !preview.Current() && !CircuitWiring.Batch( request ).Ok && target.Wires.Count == 1 &&
				target.WireInto( "A" ) == replacement, "same-endpoint replacement invalidates preview before any write" );

			preview.Preview( target, true );
			request.Preview = preview.Ends;
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), false ) && !preview.Current() &&
				!CircuitWiring.Batch( request ).Ok && target.Wires.Count == 1, "visibility-only edit invalidates preview" );
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), true ) && !preview.Current(),
				"restoring visibility does not revive preview" );
			preview.Preview( target, true );
			request.Preview = preview.Ends;
			var result = CircuitWiring.Batch( request );
			check.True( result.Ok && target.Wires.Count == 4 && selector.Binding == 0, "batch releases final selector consumer" );
			if ( !result.Ok ) return check.Result();
			var late = target.WireInto( "D" );
			var rerouted = target.WireInto( "C" );
			check.True( CircuitCableView.SetVisibility( target, "D", CircuitCableView.Snapshot( target ), true ), "later visibility edit" );
			check.True( CircuitCableView.SetRoute( target, "C", CircuitCableView.Snapshot( target ), new CircuitRoute { Width = 0.4f } ),
				"later hidden cable width edit" );
			var token = result.Object.GetComponent<CircuitWireUndoToken>( true );
			check.Equal( 2, token.RemoveWires(), "undo untouched A and B only" );
			var restored = target.WireInto( "A" );
			check.True( restored?.Source == selector && restored.Output == "Out" && restored.Route == path &&
				path.Visible && path.Paint == 3 && path.Width == 0.6f && path.Points[0] == bend, "restore exact former cable" );
			check.True( selector.Binding == 1 + (int)CircuitType.Number && !selector.Ports.FindOutput( "Out" ).Auto,
				"undo rebinds inferred output to the restored consumer" );
			check.True( target.WireInto( "B" ) is null && target.WireInto( "C" ) == rerouted && rerouted.Route.Width == 0.4f &&
				target.WireInto( "D" ) == late && late.Route.Visible && late.Route.Paint == 5, "late edits survive independently" );
			check.Equal( 0, token.RemoveWires(), "undo only once" );
			preview.Clear();
			check.True( preview.RawEnds is null && preview.Ends is null && !preview.Current(), "clear drops both snapshots" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
