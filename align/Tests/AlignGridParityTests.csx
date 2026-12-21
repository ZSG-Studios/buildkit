/// <summary>Exercise normalized offset settings through Align's host action and a stricter host policy.</summary>
public static class AlignGridParityTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var holder = new GameObject( false, "align_test_grid_parity" );
		var policy = AlignServerHost.Policy();
		var originalLimit = policy.MaxOffset;
		var originalDistance = policy.MaxMoveDistance;
		try
		{
			var tool = holder.AddComponent<AlignTool>( false );
			var act = AlignHost.Hooks().Act;
			var box = scene.Box( new Vector3( 10, 0, 0 ), Rotation.FromYaw( 90 ) );
			tool.Action = AlignActionMode.Offset;
			tool.Space = AlignSpace.Local;
			tool.GridLock = true;
			tool.MoveGrid = 8f;
			tool.TurnGrid = 30f;
			tool.GridSize = 32f;
			tool.GridAngle = 45f;
			tool.OffsetPosition = new Vector3( -12, 0, 4 );
			tool.OffsetAngles = new Angles( 0, 75, 0 );
			var local = Request( tool, box );
			var moved = act( Connection.Local, local );
			check.Equal( null, moved.Reason, "local offset accepted" );
			check.Near( new Vector3( 10, -16, 8 ), box.WorldPosition, 0.001f, "local translation follows the offset grid" );
			AlignTestAsserts.Same( check, Rotation.FromYaw( 180 ), box.WorldRotation, "local turn uses the offset grid" );

			// A preset restored above both UI limits must still obey a smaller host limit.
			box.WorldTransform = new Transform( Vector3.Zero, Rotation.Identity );
			policy.MaxOffset = 32f;
			tool.Space = AlignSpace.World;
			tool.OffsetPosition = new Vector3( 5000, -5000, 12 );
			tool.OffsetAngles = new Angles( 0, -500, 0 );
			var world = Request( tool, box );
			check.Near( new Vector3( 512, -512, 16 ), world.OffsetPosition, 0.001f, "bounded host-bound position" );
			check.Equal( -180f, world.OffsetAngles.yaw, "bounded host-bound turn" );
			var limited = act( Connection.Local, world );
			check.Equal( null, limited.Reason, "world offset accepted" );
			check.Near( new Vector3( 32, -32, 16 ), box.WorldPosition, 0.001f, "host caps each world axis independently" );
			AlignTestAsserts.Same( check, Rotation.FromYaw( -180 ), box.WorldRotation, "a bounded half-turn reverses orientation" );
			check.Equal( "#align.undo.offset", limited.UndoName, "still an offset action" );

			// Use the real host solver and movement checks without spending the player's RPC rate.
			box.WorldTransform = new Transform( Vector3.Zero, Rotation.Identity );
			policy.MaxOffset = 4096f;
			policy.MaxMoveDistance = 4096f;
			world.OffsetAngles = default;
			world.OffsetPosition = new Vector3( 512, 1, 0 );
			var markers = Game.ActiveScene.GetAll<AlignUndoMarker>().Count();
			check.Equal( "align.refuse.too_far", AlignActions.Act( Connection.Local, world ).Reason, "legal axes exceed total travel" );
			check.Near( Vector3.Zero, box.WorldPosition, 0.001f, "rejected diagonal stays put" );
			check.Equal( markers, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "rejected diagonal creates no undo" );
			world.OffsetPosition = new Vector3( -900, 0, 0 );
			check.Equal( null, AlignActions.Act( Connection.Local, world ).Reason, "single-axis hard limit accepted" );
			check.Near( new Vector3( -512, 0, 0 ), box.WorldPosition, 0.001f, "host clamps raw input before total check" );
			policy.MaxMoveDistance = 96f;
			world.OffsetPosition = new Vector3( 97, 0, 0 );
			check.Equal( "align.refuse.too_far", AlignActions.Act( Connection.Local, world ).Reason, "lower host distance still wins" );
		}
		finally
		{
			policy.MaxOffset = originalLimit;
			policy.MaxMoveDistance = originalDistance;
			holder.DestroyImmediate();
			scene.Clean();
		}
		return check.Result();
	}

	static AlignActionRequest Request( AlignTool tool, GameObject box )
	{
		tool.NormalizeOffsets();
		return new AlignActionRequest
		{
			Mode = tool.Action, Target = box, Constructs = tool.Constructs, Space = tool.Space,
			OffsetPosition = tool.OffsetPosition, OffsetAngles = tool.OffsetAngles,
			GridSize = tool.GridSize, GridAngle = tool.GridAngle
		};
	}
}
