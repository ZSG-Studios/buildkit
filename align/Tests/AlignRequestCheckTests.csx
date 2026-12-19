/// <summary>
/// The host refuses enum values that name nothing (a modified client can send any number): an
/// unknown pick mode, action, axes or nudge direction is refused with "bad_setting" and changes nothing,
/// both through the host hooks and through the tool's RPCs.
/// </summary>
public static class AlignRequestCheckTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var player = Player.FindLocalPlayer();
		GameObject holder = null;
		try
		{
			check.True( AlignRequestCheck.Known( AlignPickMode.HitPosition ) && AlignRequestCheck.Known( AlignPickMode.PlaneThreePoints ), "first and last pick modes are known" );
			check.True( !AlignRequestCheck.Known( (AlignPickMode)9 ) && !AlignRequestCheck.Known( (AlignPickMode)(-1) ), "pick modes past either end aren't" );
			check.True( AlignRequestCheck.Known( AlignActionMode.NudgeRotate ) && !AlignRequestCheck.Known( (AlignActionMode)8 ), "actions" );
			check.True( AlignRequestCheck.Known( AlignSpace.World ) && !AlignRequestCheck.Known( (AlignSpace)2 ), "axes" );
			check.True( AlignRequestCheck.Known( AlignNudgeDirection.Down ) && !AlignRequestCheck.Known( (AlignNudgeDirection)6 ), "nudge directions" );
			check.True( !AlignRequestCheck.Known( (AlignActionRequest)null ), "no request" );
			check.True( AlignRequestCheck.Finite( Vector3.One ) && !AlignRequestCheck.Finite( new Vector3( 0, float.NaN, 0 ) ) && !AlignRequestCheck.Finite( new Vector3( 0, 0, float.NegativeInfinity ) ), "finite vectors" );

			// Picks: an unknown mode is refused before anything is added, even as a pending click.
			var world = scene.World();
			var set = new AlignConstructSet();
			check.Equal( "align.refuse.bad_setting", AlignTestScene.Pick( set, (AlignPickMode)9, world, Vector3.Zero, Vector3.Up ), "unknown pick mode" );
			check.Equal( "align.refuse.bad_setting", AlignTestScene.Pick( set, (AlignPickMode)(-3), world, Vector3.Zero, Vector3.Up ), "negative pick mode" );
			check.Equal( 0, set.Count, "no construct from an unknown mode" );
			check.Equal( 0, set.Pending.Count, "no pending click from an unknown mode" );

			// Actions: each client enum is checked, whatever the action.
			var box = scene.Box( new Vector3( 0, 0, 300 ) );
			var start = box.WorldPosition;
			var act = AlignHost.Hooks().Act;
			var request = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Target = box, Constructs = set, NudgeStep = 5f };

			request.Mode = (AlignActionMode)8;
			check.Equal( "align.refuse.bad_setting", act( Connection.Local, request ).Reason, "unknown action" );
			request.Mode = AlignActionMode.Mirror;
			request.Space = (AlignSpace)5;
			check.Equal( "align.refuse.bad_setting", act( Connection.Local, request ).Reason, "unknown axes, even for an action that ignores them" );
			request.Mode = AlignActionMode.NudgeMove;
			request.Space = AlignSpace.World;
			request.NudgeDirection = (AlignNudgeDirection)(-1);
			check.Equal( "align.refuse.bad_setting", act( Connection.Local, request ).Reason, "unknown nudge direction" );
			check.Near( start, box.WorldPosition, 0.0001f, "refused requests don't move the box" );
			check.Equal( 0, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "and make no undo marker" );

			var current = box.WorldTransform;
			check.Equal( "align.refuse.bad_setting", AlignActions.Solve( new AlignActionRequest { Mode = (AlignActionMode)8, Constructs = set }, current, out var solved ), "Solve refuses an unknown action" );
			AlignTestAsserts.Same( check, current, solved, "and leaves the transform alone" );

			request.NudgeDirection = AlignNudgeDirection.Up;
			check.Equal( null, act( Connection.Local, request ).Reason, "the same request with known values runs" );
			check.Near( start + Vector3.Up * 5, box.WorldPosition, 0.01f, "and moves the box" );

			// Through the tool's RPCs, as a modified client would send them.
			check.True( player.IsValid(), "the local player is there" );
			if ( !player.IsValid() ) return check.Result();

			holder = new GameObject( player.GameObject, true, "align_test_request_check" );
			var tool = holder.AddComponent<AlignTool>( false );
			var target = scene.Box( player.WorldPosition + player.WorldRotation.Forward * 150 + Vector3.Up * 40 );
			var bounds = target.GetBounds();
			var top = bounds.Center + Vector3.Up * bounds.Size.z * 0.5f;
			var point = new ToolMode.SelectionPoint
			{
				GameObject = target,
				LocalTransform = target.WorldTransform.ToLocal( new Transform( top, Rotation.LookAt( Vector3.Up ) ) )
			};

			tool.Pick( point, (AlignPickMode)42 );
			check.Equal( 0, tool.Constructs.Count + tool.Constructs.Pending.Count, "the pick RPC adds nothing for an unknown mode" );

			var before = target.WorldPosition;
			tool.Apply( point, AlignActionMode.NudgeMove, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				(AlignSpace)9, AlignNudgeDirection.Up, 4f, 1f );
			tool.Apply( point, AlignActionMode.NudgeMove, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				AlignSpace.World, (AlignNudgeDirection)17, 4f, 1f );
			tool.Apply( point, (AlignActionMode)99, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				AlignSpace.World, AlignNudgeDirection.Up, 4f, 1f );
			check.Near( before, target.WorldPosition, 0.0001f, "the action RPC moves nothing for unknown enums" );

			// The same RPCs with known values do reach the host, so the refusals above came from the checks.
			tool.Pick( point, AlignPickMode.HitPosition );
			check.Equal( 1, tool.Constructs.Count, "the pick RPC with a known mode adds a construct" );
			tool.Apply( point, AlignActionMode.NudgeMove, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				AlignSpace.World, AlignNudgeDirection.Up, 4f, 1f );
			check.Near( before + Vector3.Up * 4, target.WorldPosition, 0.01f, "the action RPC with known values moves the box" );
		}
		finally
		{
			if ( holder.IsValid() ) holder.DestroyImmediate();
			scene.Clean();
		}

		return check.Result();
	}
}
