/// <summary>Only unchanged placement geometry is reusable while aiming at a prop.</summary>
public static class StackGhostReuseTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var holder = new GameObject( false, "stack_test_ghost_reuse" );
		var prop = StackFixture.Prop();
		try
		{
			var tool = holder.AddComponent<StackTool>( false );
			tool.Count = 10;
			var first = tool.GhostPlacements( prop );
			check.True( first.Count == 10 && first == tool.GhostPlacements( prop ), "unchanged aim reuses the full preview" );
			tool.HostMaxPerStack = 2;
			tool.Pending = 1;
			check.True( first == tool.GhostPlacements( prop ) && !StackTool.CanStack( true, tool.Count, tool.HostMaxPerStack, tool.Pending ),
				"live restrictions do not change preview geometry or permit stacking" );

			prop.WorldPosition += Vector3.Forward * 0.125f;
			var moved = tool.GhostPlacements( prop );
			check.True( moved != first, "movement invalidates the preview" );
			check.Near( first[0].Position + Vector3.Forward * 0.125f, moved[0].Position, 0.001f, "small movement follows the source" );
			prop.WorldRotation = Rotation.FromYaw( 45 );
			var rotated = tool.GhostPlacements( prop );
			check.True( rotated != moved, "rotation invalidates the preview" );
			check.Near( prop.WorldRotation.Forward, rotated[0].Rotation.Forward, 0.001f, "new orientation follows the source" );
			tool.Direction = StackDirection.Back;
			tool.Offset = new Vector3( 8, 0, 0 );
			tool.GridLock = true;
			tool.RotatePerItem = true;
			tool.Turn = new Angles( 0, 16, 0 );
			tool.Count = 2;
			var edited = tool.GhostPlacements( prop );
			var expected = StackPlacement.PlaceAll( tool.Layout(), prop.WorldTransform, StackSource.Bounds( prop ), 2 );
			check.Equal( 2, edited.Count, "copy count refreshed" );
			check.Near( expected[1].Position, edited[1].Position, 0.001f, "edited chain matches placement" );
			check.Near( expected[1].Rotation.Forward, edited[1].Rotation.Forward, 0.001f, "edited turn matches placement" );
			tool.Turn = new Angles( 0, 14, 0 );
			check.True( edited == tool.GhostPlacements( prop ) && tool.Turn.yaw == 15f, "equivalent snapped settings reuse the preview" );
			check.True( tool.GhostPlacements( null ) is null, "lost aim cancels the preview" );
			check.True( tool.GhostPlacements( prop ) != edited, "reacquiring starts a fresh preview" );
		}
		finally
		{
			StackFixture.Destroy( prop );
			StackFixture.Destroy( holder );
		}
		return check.Result();
	}
}
