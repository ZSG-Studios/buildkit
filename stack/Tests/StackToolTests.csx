/// <summary>
/// The tool's settings have the planned defaults and turn into the layout the placement math reads.
/// </summary>
public static class StackToolTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var go = new GameObject( false, "stack_test_tool" );

		try
		{
			var tool = go.AddComponent<StackTool>();
			check.Equal( 3, tool.Count, "default count" );
			check.Equal( StackDirection.Up, tool.Direction, "default direction" );
			check.Equal( StackSpace.Prop, tool.Space, "default space" );
			check.True( tool.Freeze, "freeze by default" );
			check.Equal( StackWeld.None, tool.Weld, "no weld by default" );
			check.True( tool.CopyMaterial && tool.CopyColour && tool.CopyPhysics, "copy look and physics by default" );
			check.Equal( "#stack.tool.description", tool.Description, "description phrase" );

			tool.Direction = StackDirection.Back;
			tool.Space = StackSpace.World;
			tool.Offset = new Vector3( 1, 2, 3 );
			tool.Turn = new Angles( 4, 5, 6 );
			tool.RotatePerItem = true;
			var layout = tool.Layout();
			check.Equal( StackDirection.Back, layout.Direction, "layout direction" );
			check.Equal( StackSpace.World, layout.Space, "layout space" );
			check.Near( new Vector3( 1, 2, 3 ), layout.Offset, 0.001f, "layout offset" );
			check.Near( 5f, layout.Rotation.yaw, 0.001f, "layout rotation" );
			check.True( layout.RotatePerItem, "layout per item" );
			check.Equal( 10, StackTool.MaxGhosts, "the ghost shows a full player stack" );
			tool.Count = 0;
			check.Equal( 1, tool.Count, "minimum one copy" );
			tool.Count = 100;
			tool.MoveGrid = 1024f;
			tool.TurnGrid = 180f;
			tool.Offset = new Vector3( -4096, 4096, 2.125f );
			tool.Turn = new Angles( 360, -360, -1.25f );
			layout = tool.Layout();
			check.Equal( 10, tool.Count, "legacy count bounded" );
			check.Equal( 32f, tool.MoveGrid, "movement grid bounded" );
			check.Equal( 90f, tool.TurnGrid, "turn grid bounded" );
			check.Near( new Vector3( -512, 512, 2.125f ), layout.Offset, 0.001f, "legacy offsets and unlocked precision" );
			check.Equal( 180f, layout.Rotation.pitch, "pitch endpoint" );
			check.Equal( -180f, layout.Rotation.yaw, "yaw endpoint" );
			check.Equal( -1.25f, layout.Rotation.roll, "unlocked roll precision" );
			tool.GridLock = true;
			tool.Offset = new Vector3( -16, 16, 64 );
			tool.Turn = new Angles( -45, 45, 180 );
			layout = tool.Layout();
			check.Near( new Vector3( -32, 32, 64 ), layout.Offset, 0.001f, "locked movement rounds ties away from zero" );
			check.Equal( -90f, layout.Rotation.pitch, "negative half step" );
			check.Equal( 90f, layout.Rotation.yaw, "positive half step" );
			check.Equal( 180f, layout.Rotation.roll, "locked endpoint" );

			// The crosshair: valid over a prop within the limit, and not while a stack is still placed.
			check.True( StackTool.CanStack( true, 3, 0, 0 ), "a prop, a count and nothing running" );
			check.True( !StackTool.CanStack( true, 3, 0, 1 ), "not while a stack is still being placed" );
			check.True( !StackTool.CanStack( false, 3, 0, 0 ), "not without a prop" );
			check.True( !StackTool.CanStack( true, 0, 0, 0 ), "not for no copies" );
			check.True( !StackTool.CanStack( true, 3, 2, 0 ), "not past the host's limit" );
			check.True( StackTool.CanStack( true, 2, 2, 0 ), "up to the host's limit" );
			check.True( StackTool.CanStack( true, 10, 0, 0 ), "ten is valid at an unlimited host" );
			check.True( !StackTool.CanStack( true, 11, 50, 0 ), "higher server quota cannot lift player ceiling" );

			// Sandbox reads the status every frame: it must not need text a script can't translate.
			tool.Pending = 3;
			check.True( tool.Status is null, "no status text (the hints carry the state)" );
		}
		finally
		{
			go.DestroyImmediate();
		}

		return check.Result();
	}
}
