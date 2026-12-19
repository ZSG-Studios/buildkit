/// <summary>
/// Host paths that must not leave the world in a state undo can't fix or that holds broken numbers:
/// a tool with no player doesn't move anything (there is no undo history to add to), and a construct
/// whose position isn't a real number is never added.
/// </summary>
public static class AlignHostGapTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var holder = new GameObject( true, "align_test_no_player" );
		try
		{
			// A tool that isn't held by a player: no undo entry is possible, so no move.
			var tool = holder.AddComponent<AlignTool>( false );
			var box = scene.Box( new Vector3( 0, 0, 500 ) );
			var start = box.WorldPosition;
			var request = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Target = box, Constructs = tool.Constructs, NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up };
			check.Equal( "align.refuse.unavailable", tool.RunAction( Connection.Local, request ), "no player, no action" );
			check.Near( start, box.WorldPosition, 0.0001f, "the box stayed put" );
			check.Equal( 0, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "no orphan undo marker" );

			// Averaging a point that isn't a real number is refused, not stored.
			var set = new AlignConstructSet();
			AlignTestScene.Add( set, AlignConstructKind.Point, Vector3.Zero, Vector3.Zero );
			AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( float.PositiveInfinity, 0, 0 ), Vector3.Zero );
			check.Equal( "align.refuse.bad_point", AlignHost.Hooks().Average( Connection.Local, set ), "an infinite point can't be averaged" );
			check.Equal( 2, set.Count, "nothing was added" );

			// Huge but finite averages are fine.
			var big = new AlignConstructSet();
			AlignTestScene.Add( big, AlignConstructKind.Point, Vector3.One * 1e6f, Vector3.Zero );
			AlignTestScene.Add( big, AlignConstructKind.Point, Vector3.One * -1e6f, Vector3.Zero );
			check.Equal( null, AlignHost.Hooks().Average( Connection.Local, big ), "finite points average" );
			check.Near( Vector3.Zero, big.Items[2].WorldOrigin(), 0.01f, "at their middle" );
		}
		finally
		{
			holder.DestroyImmediate();
			scene.Clean();
		}

		return check.Result();
	}
}
