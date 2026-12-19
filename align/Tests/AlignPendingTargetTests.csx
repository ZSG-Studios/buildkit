/// <summary>
/// A root flagged NotSaved by something other than Align (a prop waiting in another addon's removal
/// queue) is not a target: picks on it or its children and actions on it are refused "no_target",
/// and it doesn't move. Align's own undo markers don't count, and the map stays pickable.
/// </summary>
public static class AlignPendingTargetTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var box = scene.Box( new Vector3( 0, 900, 400 ) );
			var child = new GameObject( box, true, "align_test_child" );
			var start = box.WorldPosition;
			var set = new AlignConstructSet();
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, start, Vector3.Up ), "a saved box can be picked" );
			check.True( !AlignRequestCheck.Pending( box ), "it isn't pending" );

			box.Flags |= GameObjectFlags.NotSaved;
			check.True( AlignRequestCheck.Pending( box ), "a NotSaved root is pending" );
			check.True( AlignRequestCheck.Pending( child ), "and so is its child" );
			check.Equal( "align.refuse.no_target", AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, start, Vector3.Up ), "a pick on it is refused" );
			check.Equal( "align.refuse.no_target", AlignTestScene.Pick( set, AlignPickMode.BoundsCenter, child, start, Vector3.Up ), "a pick on its child is refused" );
			check.Equal( 1, set.Count, "the refused picks added nothing" );

			var nudge = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Target = box, Constructs = set, NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up };
			check.Equal( "align.refuse.no_target", AlignHost.Hooks().Act( Connection.Local, nudge ).Reason, "an action on it is refused" );
			check.Near( start, box.WorldPosition, 0.0001f, "and it didn't move" );
			check.Equal( 0, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "no undo marker was made" );

			box.Flags &= ~GameObjectFlags.NotSaved;
			check.Equal( null, AlignHost.Hooks().Act( Connection.Local, nudge ).Reason, "once it isn't pending the action runs" );

			// Align's own hidden undo markers are NotSaved too, but they are Align's.
			var marker = Game.ActiveScene.GetAll<AlignUndoMarker>().FirstOrDefault();
			check.True( marker is not null, "the action made an undo marker" );
			if ( marker is not null ) check.True( !AlignRequestCheck.Pending( marker.GameObject ), "Align's own marker isn't pending" );

			var world = scene.World();
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, world, Vector3.Zero, Vector3.Up ), "the map is still pickable" );
			check.True( !AlignRequestCheck.Pending( null ), "no object isn't pending" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
