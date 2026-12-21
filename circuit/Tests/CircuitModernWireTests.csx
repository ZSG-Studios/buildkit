public static class CircuitModernWireTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = rig.Spawn( "comms.plug" );
			var target = rig.Spawn( "comms.socket" );
			var other = rig.Spawn( "input.constant" );
			foreach ( var part in new[] { source, target, other } ) Ownable.Set( part.GameObject, Connection.Local );
			var bend = new CircuitBend { Anchor = other.GameObject, Offset = Vector3.Up * 10 };
			var path = new CircuitRoute { Visible = true, Paint = 3 };
			path.Points.Add( bend );
			var link = CircuitWiring.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = other, Output = "Out", Target = target, Input = "A", Path = path, Group = 810 } );
			check.True( link.Ok, "create painted cable" );
			var original = target.WireInto( "A" );
			check.True( !CircuitCableView.SetVisibility( target, "A", "stale", false ) && path.Visible, "stale visibility edit" );
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), false ) && !path.Visible, "hide cable" );
			check.True( CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), true ) && path.Visible && target.WireInto( "A" ) == original && path.Points[0] == bend, "preserve wire and bend" );
			var before = bend.Resolve( Vector3.Zero );
			other.WorldPosition += Vector3.Up;
			check.Near( 1f, before.Distance( bend.Resolve( Vector3.Zero ) ), 0.001f, "anchor follows prop" );
			var batch = new CircuitBatch { Source = source };
			batch.Preview( target, false );
			check.True( batch.Selected.Count == 3 && !batch.Selected.Contains( "A" ), "skip occupied A" );
			batch.Toggle( "A" );
			var request = new CircuitLinkRequest { Source = source, Target = target, Inputs = batch.Selected.ToArray(), Group = 811,
				Caller = Connection.Local, Preview = "stale" };
			check.True( !CircuitWiring.Batch( request ).Ok && target.Wires.Count == 1, "reject stale preview" );
			request.Preview = batch.Ends;
			var result = CircuitWiring.Batch( request );
			check.True( result.Ok && target.Wires.Count == 4, "commit A through D" );
			if ( result.Ok )
			{
				rig.Wire( other, "Out", target, "D" );
				var token = result.Object.GetComponent<CircuitWireUndoToken>( true );
				check.Equal( 3, token.RemoveWires(), "one undo except later edit" );
				check.True( target.WireInto( "A" )?.Route == path && target.WireInto( "D" )?.Source == other, "restore path, retain later edit" );
			}
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
