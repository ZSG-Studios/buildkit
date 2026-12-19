/// <summary>
/// The tool's host entry points, on a tool under the local player: picking, acting, averaging,
/// removing and clearing, and that each action is one entry in the player's undo history.
/// </summary>
public static class AlignToolTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "align_test_tool" );
		var tool = holder.AddComponent<AlignTool>( false );
		try
		{
			var box = scene.Box( player.WorldPosition + player.WorldRotation.Forward * 200 + Vector3.Up * 40 );
			var start = box.WorldTransform;
			var bounds = box.GetBounds();
			var top = bounds.Center + Vector3.Up * bounds.Size.z * 0.5f;
			var local = box.WorldTransform.ToLocal( new Transform( top, Rotation.LookAt( Vector3.Up ) ) );

			check.Equal( null, tool.RunPick( Connection.Local, AlignPickMode.HitPosition, box, local ), "pick on the box" );
			check.Equal( null, tool.RunPick( Connection.Local, AlignPickMode.HitPosition, box, local ), "pick again" );
			check.Equal( 2, tool.Constructs.Count, "two points on the tool" );

			check.Equal( null, tool.RunAverage( Connection.Local ), "average from the tool" );
			check.Equal( 3, tool.Constructs.Count, "average point added" );
			tool.RemoveConstruct( 2 );
			check.Equal( 2, tool.Constructs.Count, "removed again" );

			// Move from the box's top to a point 30 units higher.
			tool.Constructs.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, top + Vector3.Up * 30, Vector3.Zero ) );
			var request = new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = box, Constructs = tool.Constructs, SourceSlot = 1, TargetSlot = 3 };
			check.Equal( null, tool.RunAction( Connection.Local, request ), "move from the tool" );
			check.Near( start.Position + Vector3.Up * 30, box.WorldPosition, 0.01f, "box moved up" );

			// One undo puts it back.
			Player.RunUndo( Connection.Local );
			check.Near( start.Position, box.WorldPosition, 0.01f, "undo put the box back" );

			// Two actions are two undo entries.
			check.Equal( null, tool.RunAction( Connection.Local, request ), "first move" );
			var afterFirst = box.WorldPosition;
			check.Equal( null, tool.RunAction( Connection.Local, request ), "second move" );
			Player.RunUndo( Connection.Local );
			check.Near( afterFirst, box.WorldPosition, 0.01f, "the first undo only reverts the second move" );
			Player.RunUndo( Connection.Local );
			check.Near( start.Position, box.WorldPosition, 0.01f, "the second undo reverts the first" );

			// A refused action is reported and adds nothing.
			request.Mode = AlignActionMode.Mirror;
			check.Equal( "align.refuse.need_plane", tool.RunAction( Connection.Local, request ), "refusal comes back from the tool" );

			tool.ClearConstructs();
			check.Equal( 0, tool.Constructs.Count, "cleared" );

			// What the tool highlights follows its settings.
			AlignTestScene.Add( tool.Constructs, AlignConstructKind.Line, Vector3.Zero, Vector3.Up );
			AlignTestScene.Add( tool.Constructs, AlignConstructKind.Line, Vector3.One, Vector3.Up );
			tool.Action = AlignActionMode.AlignLines;
			check.Equal( 0, tool.SourceIndex(), "source is the first line" );
			check.Equal( 1, tool.TargetIndex( 0 ), "target is the second line" );
			tool.Action = AlignActionMode.Offset;
			check.Equal( -1, tool.SourceIndex(), "offsets use no construct" );
		}
		finally
		{
			holder.DestroyImmediate();
			scene.Clean();
		}

		return check.Result();
	}
}
