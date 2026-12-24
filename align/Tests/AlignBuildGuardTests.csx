public static class AlignBuildGuardTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var saved = AlignBuildGuard.Current();
		var rule = AlignBuildGuard.Rule();
		AlignBuildGuard.Use( null );
		var scene = new AlignTestScene();
		try
		{
			var root = scene.Box( new Vector3( 0, 900, 400 ) );
			var hit = new GameObject( root, true, "align_guard_hit" );
			root.NetworkSpawn( true, null );
			check.Equal( root, AlignMover.MovableRoot( hit ), "child resolves to the networked root" );
			var start = root.WorldPosition;
			var request = new AlignActionRequest
			{
				Mode = AlignActionMode.NudgeMove, Target = hit, Constructs = new AlignConstructSet(),
				NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up
			};
			var caller = Connection.Local;
			AlignBuildGuard.Install( ( who, go, duplicate ) => go != root || duplicate );
			check.Equal( "align.refuse.not_yours", AlignActions.Act( caller, request ).Reason, "root veto" );
			AlignBuildGuard.Install( ( who, go, duplicate ) => go != hit || duplicate );
			check.Equal( "align.refuse.not_yours", AlignActions.Act( caller, request ).Reason, "child veto" );
			check.Near( start, root.WorldPosition, 0.0001f, "neither refusal moves the root" );
			check.Equal( 0, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "no undo marker on refusal" );

			AlignBuildGuard.Install( null );
			check.Equal( null, AlignActions.Act( caller, request ).Reason, "standalone move" );
			check.Near( start + Vector3.Up * 5f, root.WorldPosition, 0.0001f, "normal root displacement" );
		}
		finally
		{
			AlignBuildGuard.Install( saved );
			AlignBuildGuard.Use( rule );
			scene.Clean();
		}
		return check.Result();
	}
}
