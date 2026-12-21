/// <summary>Compare a restored layout's ghost transforms with copies made by a fresh primary action.</summary>
public static class StackGridParityTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var holder = new GameObject( false, "stack_test_grid_parity" );
		var prop = StackFixture.Prop( StackFixture.Origin, Rotation.FromYaw( 30 ) );
		StackJob job = null;
		try
		{
			var tool = holder.AddComponent<StackTool>( false );
			tool.Count = 2;
			tool.Direction = StackDirection.Up;
			tool.Space = StackSpace.Prop;
			tool.RotatePerItem = true;
			tool.GridLock = true;
			tool.MoveGrid = 8f;
			tool.TurnGrid = 15f;
			var rawMove = new Vector3( 5100, -132, 4 );
			var rawTurn = new Angles( 7.5f, -22.5f, 490 );
			tool.Offset = rawMove;
			tool.Turn = rawTurn;

			// Same path as DrawGhosts, without opening a menu or drawing into the scene.
			var layout = tool.Layout();
			var preview = StackPlacement.PlaceAll( layout, prop.WorldTransform, StackSource.Bounds( prop ),
				Math.Min( tool.Count, StackTool.MaxGhosts ) );
			check.Equal( 2, preview.Count, "both copies previewed" );
			check.Near( new Vector3( 512, -136, 8 ), layout.Offset, 0.001f, "preview bounds the preset and snaps beyond slider travel" );
			check.Equal( 180f, layout.Rotation.roll, "preview caps roll before rotation" );

			// Reapply the raw preset so the primary path cannot rely on a prior ghost frame.
			tool.Offset = rawMove;
			tool.Turn = rawTurn;
			tool.NormalizeOffsets();
			var request = StackRequest.From( tool.Count, (int)tool.Direction, (int)tool.Space, tool.Offset, tool.Turn,
				tool.RotatePerItem, tool.Freeze, (int)tool.Weld, tool.NoCollide, tool.CopyMaterial, tool.CopyColour, tool.CopyPhysics );
			check.Near( layout.Offset, request.Layout.Offset, 0.001f, "host receives the preview offset" );
			check.Equal( 15f, request.Layout.Rotation.pitch, "host pitch" );
			check.Equal( -30f, request.Layout.Rotation.yaw, "host yaw" );
			check.Equal( layout.Rotation.roll, request.Layout.Rotation.roll, "host roll" );
			job = StackServerHost.Begin( Connection.Local, prop, request, null, out var refusal );
			check.True( job is not null, $"normalized stack accepted ({refusal?.Reason})" );
			if ( job is null ) return check.Result();
			StackFixture.Run( job, perStep: 1 );
			var copies = job.Copies();
			check.True( job.Done && copies.Count == 2, "completed across placement steps" );
			for ( var i = 0; i < Math.Min( copies.Count, preview.Count ); i++ )
			{
				var actual = copies[i].WorldTransform;
				check.Near( preview[i].Position, actual.Position, 0.01f, $"copy {i} ghost position" );
				check.Near( preview[i].Rotation.Forward, actual.Rotation.Forward, 0.001f, $"copy {i} ghost forward" );
				check.Near( preview[i].Rotation.Up, actual.Rotation.Up, 0.001f, $"copy {i} ghost up" );
			}
		}
		finally
		{
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
			StackFixture.Destroy( holder );
		}
		return check.Result();
	}
}
