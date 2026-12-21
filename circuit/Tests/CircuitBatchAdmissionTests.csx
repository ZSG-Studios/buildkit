/// <summary>Simulate an intervening host edit between preview and submission, without a second client.</summary>
public static class CircuitBatchAdmissionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = rig.Spawn( "comms.plug" );
			var target = rig.Spawn( "comms.socket" );
			var editor = rig.Spawn( "input.constant" );
			foreach ( var part in new[] { source, target, editor } ) Ownable.Set( part.GameObject, Connection.Local );
			var preview = new CircuitBatch { Source = source };
			preview.Preview( target, false );
			check.Equal( 4, preview.Selected.Count, "four unique inputs" );
			var request = new CircuitLinkRequest { Caller = Connection.Local, Source = source, Target = target,
				Inputs = preview.Selected.ToArray(), Preview = preview.Ends, Group = 12176, WirePaint = 4 };
			check.Equal( null, rig.Wire( editor, "Out", target, "D" ), "intervening edit to last input" );
			var old = target.WireInto( "D" );
			check.True( !CircuitWiring.Batch( request ).Ok && target.Wires.Count == 1 && target.WireInto( "D" ) == old,
				"stale preview cannot apply the first three links" );

			preview.Preview( target, false );
			check.True( preview.Selected.Count == 3 && !preview.Selected.Contains( "D" ), "preview skips occupied D" );
			request.Preview = preview.Ends;
			request.Inputs = new[] { "A", "B", "C", "a" };
			check.True( !CircuitWiring.Batch( request ).Ok && target.Wires.Count == 1, "case-insensitive duplicate refused atomically" );
			request.Inputs = new[] { "A", "B", "C", "Missing" };
			check.True( !CircuitWiring.Batch( request ).Ok && target.Wires.Count == 1, "invalid final port cannot commit prefix" );
			check.True( CircuitSystem.State().UndoTokens.TokenFor( Connection.Local.Id, 12176 ) is null, "no failed batch token" );

			preview.Toggle( "D" );
			request.Inputs = preview.Selected.ToArray();
			var earlier = CircuitSystem.State().UndoTokens.Make( target.Scene, Connection.Local.Id, 12176 );
			var result = CircuitWiring.Batch( request );
			check.True( result.Ok && result.New && result.Object.IsValid() && result.Object != earlier.GameObject,
				"batch has its own undo even after a reused group number" );
			if ( !result.Ok || !result.Object.IsValid() ) return check.Result();
			var token = result.Object.GetComponent<CircuitWireUndoToken>( true );
			check.Equal( 4, token.Records.Count, "one record per selected input" );
			check.True( target.Wires.Count == 4 && target.Wires.All( w => w.Source == source && w.Route?.Paint == 4 ),
				"entire selection committed" );
			check.Equal( 4, token.RemoveWires(), "one undo for the full batch" );
			check.True( target.Wires.Count == 1 && target.WireInto( "D" )?.Source == editor, "old D restored alone" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
