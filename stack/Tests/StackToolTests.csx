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
			check.True( StackTool.MaxGhosts >= 1, "the ghost shows copies" );

			// The crosshair: valid over a prop within the limit, and not while a stack is still placed.
			check.True( StackTool.CanStack( true, 3, 0, 0 ), "a prop, a count and nothing running" );
			check.True( !StackTool.CanStack( true, 3, 0, 1 ), "not while a stack is still being placed" );
			check.True( !StackTool.CanStack( false, 3, 0, 0 ), "not without a prop" );
			check.True( !StackTool.CanStack( true, 0, 0, 0 ), "not for no copies" );
			check.True( !StackTool.CanStack( true, 3, 2, 0 ), "not past the host's limit" );
			check.True( StackTool.CanStack( true, 2, 2, 0 ), "up to the host's limit" );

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
