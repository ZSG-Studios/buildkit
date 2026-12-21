/// <summary>
/// The tool's owner → host RPC entry points run on the host for the local player: a pick through
/// <see cref="AlignTool.Pick"/> adds a construct, and an action through <see cref="AlignTool.Apply"/>
/// moves the prop (the local player is the host, so CanTarget allows it).
/// </summary>
public static class AlignRpcTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "align_test_rpc" );
		var tool = holder.AddComponent<AlignTool>( false );
		try
		{
			var box = scene.Box( player.WorldPosition + player.WorldRotation.Forward * 150 + Vector3.Up * 40 );
			var bounds = box.GetBounds();
			var top = bounds.Center + Vector3.Up * bounds.Size.z * 0.5f;
			var point = new ToolMode.SelectionPoint
			{
				GameObject = box,
				LocalTransform = box.WorldTransform.ToLocal( new Transform( top, Rotation.LookAt( Vector3.Up ) ) )
			};

			tool.Pick( point, AlignPickMode.HitPosition );
			check.Equal( 1, tool.Constructs.Count, "the pick RPC added a construct" );

			var start = box.WorldPosition;
			tool.Apply( point, AlignActionMode.NudgeMove, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				AlignSpace.World, AlignNudgeDirection.Up, 4f, 1f );
			check.Near( start + Vector3.Up * 4, box.WorldPosition, 0.01f, "the action RPC moved the box" );

			// Same valid selection on the same owned box, now beyond the host player's reach.
			var far = player.EyeTransform.Position + Vector3.Forward * 1100f;
			box.WorldPosition = far;
			var markers = Game.ActiveScene.GetAll<AlignUndoMarker>().Count();
			tool.Pick( point, AlignPickMode.HitPosition );
			check.Equal( 1, tool.Constructs.Count, "distant pick adds no construct" );
			tool.Apply( point, AlignActionMode.NudgeMove, 0, 0, true, false, 0f, 8f, 0f, Vector3.Zero, default,
				AlignSpace.World, AlignNudgeDirection.Up, 4f, 1f );
			check.Near( far, box.WorldPosition, 0.01f, "distant action RPC refused" );
			check.Equal( markers, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "distant action adds no undo" );

			tool.ClearConstructs();
			check.Equal( 0, tool.Constructs.Count, "the clear RPC cleared" );
		}
		finally
		{
			holder.DestroyImmediate();
			scene.Clean();
		}

		return check.Result();
	}
}
