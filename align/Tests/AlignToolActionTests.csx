/// <summary>
/// Every owner → host RPC goes through the host game's tool-action events, so a host game can cancel
/// it: picks, actions and averages (secondary/primary), and removing or clearing constructs (reload).
/// Removing and clearing also count against the request rate limit.
/// </summary>
public static class AlignToolActionTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "align_test_tool_action" );
		var listenerObject = new GameObject( true, "align_test_listener" );
		var policy = AlignServerHost.Policy();
		try
		{
			var tool = holder.AddComponent<AlignTool>( false );
			var listener = listenerObject.AddComponent<AlignTestListener>();
			var box = scene.Box( player.WorldPosition + player.WorldRotation.Forward * 150 + Vector3.Up * 40 );
			var bounds = box.GetBounds();
			var top = bounds.Center + Vector3.Up * bounds.Size.z * 0.5f;
			var point = new ToolMode.SelectionPoint
			{
				GameObject = box,
				LocalTransform = box.WorldTransform.ToLocal( new Transform( top, Rotation.LookAt( Vector3.Up ) ) )
			};

			AlignTestScene.Add( tool.Constructs, AlignConstructKind.Point, Vector3.Zero, Vector3.Zero );
			AlignTestScene.Add( tool.Constructs, AlignConstructKind.Point, Vector3.One, Vector3.Zero );

			// Cancelled by the host game: nothing changes.
			listener.Cancel = true;
			var start = box.WorldPosition;
			tool.Pick( point, AlignPickMode.HitPosition );
			tool.Apply( point, AlignActionMode.NudgeMove, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				AlignSpace.World, AlignNudgeDirection.Up, 4f, 1f );
			tool.AverageConstructs();
			tool.RemoveConstruct( 0 );
			tool.ClearConstructs();
			check.Equal( 5, listener.Started, "every RPC asked the host game" );
			check.Equal( 0, listener.Posted, "and none finished" );
			check.Equal( 2, tool.Constructs.Count, "cancelled picks, averages, removes and clears change no constructs" );
			check.Near( start, box.WorldPosition, 0.0001f, "a cancelled action moves nothing" );

			// Allowed: each one runs and fires its post action.
			listener.Cancel = false;
			listener.Started = 0;
			tool.AverageConstructs();
			check.Equal( 3, tool.Constructs.Count, "the average RPC adds a point" );
			check.True( listener.LastInput == ToolInput.Secondary, "averaging is a secondary action" );
			tool.RemoveConstruct( 0 );
			check.Equal( 2, tool.Constructs.Count, "the remove RPC removes one" );
			check.True( listener.LastInput == ToolInput.Reload, "removing is a reload action" );
			tool.RemoveConstruct( 40 );
			check.Equal( 2, tool.Constructs.Count, "removing an index that isn't there changes nothing" );
			check.Equal( 3, listener.Posted, "average and both removes finished" );

			// The rate limit covers removing and clearing (the clock doesn't move during a test).
			policy.MaxRequestsPerSecond = 1;
			AlignServerHost.Rate().Clear();
			tool.RemoveConstruct( 0 );
			check.Equal( 1, tool.Constructs.Count, "the first remove in the second runs" );
			tool.ClearConstructs();
			check.Equal( 1, tool.Constructs.Count, "a clear over the limit is refused" );
			policy.MaxRequestsPerSecond = 0;
			tool.ClearConstructs();
			check.Equal( 0, tool.Constructs.Count, "without a limit the clear runs" );
		}
		finally
		{
			listenerObject.DestroyImmediate();
			holder.DestroyImmediate();
			scene.Clean();
		}

		return check.Result();
	}
}
