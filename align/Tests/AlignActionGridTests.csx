/// <summary>
/// Snap to grid, offsets and nudges through the host hook, with client values clamped by the policy.
/// </summary>
public static class AlignActionGridTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var policy = AlignServerHost.Policy();
		try
		{
			var act = AlignHost.Hooks().Act;
			var set = new AlignConstructSet();
			var box = scene.Box( new Vector3( 3, 13, 29 ), Rotation.From( 2, 47, 0 ) );

			var snap = new AlignActionRequest { Mode = AlignActionMode.SnapToGrid, Target = box, Constructs = set, GridSize = 8f, GridAngle = 15f };
			var snapped = act( Connection.Local, snap );
			check.Equal( null, snapped.Reason, "snap allowed" );
			check.Near( new Vector3( 0, 16, 32 ), box.WorldPosition, 0.001f, "on the grid" );
			AlignTestAsserts.Same( check, Rotation.From( 0, 45, 0 ), box.WorldRotation, "angles on 15 degree steps" );
			check.Equal( "#align.undo.snap", snapped.UndoName, "undo title" );

			box.WorldPosition = new Vector3( 0.3f, 0, 0 );
			snap.GridSize = 0f;
			act( Connection.Local, snap );
			check.Near( policy.MinGrid * MathF.Round( 0.3f / policy.MinGrid ), box.WorldPosition.x, 0.0001f, "grid size clamped up to the minimum" );

			box.WorldPosition = new Vector3( 3000, 0, 0 );
			snap.GridSize = 1e9f;
			snap.GridAngle = 180f;
			box.WorldRotation = Rotation.FromYaw( 70 );
			act( Connection.Local, snap );
			AlignTestAsserts.Same( check, Rotation.FromYaw( 90 ), box.WorldRotation, "snap angle capped at 90" );
			check.Near( 3008f, box.WorldPosition.x, 0.001f, "grid size clamped down to the maximum (64)" );

			// Offset in the prop's axes.
			box.WorldTransform = new Transform( new Vector3( 10, 0, 0 ), Rotation.FromYaw( 90 ) );
			var offset = new AlignActionRequest
			{
				Mode = AlignActionMode.Offset, Target = box, Constructs = set,
				OffsetPosition = new Vector3( 5, 0, 0 ), OffsetAngles = new Angles( 0, 90, 0 ), Space = AlignSpace.Local
			};
			var offsetResult = act( Connection.Local, offset );
			check.Equal( null, offsetResult.Reason, "offset allowed" );
			check.Near( new Vector3( 10, 5, 0 ), box.WorldPosition, 0.001f, "moved along the prop's forward" );
			check.Near( Vector3.Backward, box.WorldRotation.Forward, 0.001f, "turned by the offset angles" );
			check.Equal( "#align.undo.offset", offsetResult.UndoName, "undo title" );

			offset.Space = AlignSpace.World;
			offset.OffsetAngles = default;
			offset.OffsetPosition = new Vector3( 0, 0, 1e9f );
			act( Connection.Local, offset );
			check.Near( 0f + policy.MaxOffset, box.WorldPosition.z, 0.01f, "offset clamped to the policy's maximum" );

			offset.OffsetPosition = new Vector3( float.NaN, 0, 0 );
			var nanResult = act( Connection.Local, offset );
			check.Equal( null, nanResult.Reason, "NaN offsets are treated as zero" );
			check.True( AlignMath.IsFinite( box.WorldTransform ), "and never reach the object" );

			// Nudges.
			box.WorldTransform = new Transform( Vector3.Zero, Rotation.FromYaw( 90 ) );
			var nudge = new AlignActionRequest
			{
				Mode = AlignActionMode.NudgeMove, Target = box, Constructs = set,
				NudgeDirection = AlignNudgeDirection.Forward, NudgeStep = 0.25f, Space = AlignSpace.Local
			};
			var nudged = act( Connection.Local, nudge );
			check.Equal( null, nudged.Reason, "nudge allowed" );
			check.Near( new Vector3( 0, 0.25f, 0 ), box.WorldPosition, 0.0001f, "a quarter unit along the prop's forward" );
			check.Equal( "#align.undo.nudge", nudged.UndoName, "undo title" );

			nudge.Space = AlignSpace.World;
			nudge.NudgeDirection = AlignNudgeDirection.Down;
			act( Connection.Local, nudge );
			check.Near( new Vector3( 0, 0.25f, -0.25f ), box.WorldPosition, 0.0001f, "a quarter unit down in the world" );

			nudge.NudgeStep = 50f;
			AlignActions.Solve( nudge, box.WorldTransform, out var large );
			check.Near( 16f, large.Position.Distance( box.WorldPosition ), 0.001f, "nudge maximum" );
			nudge.NudgeStep = 0.01f;
			AlignActions.Solve( nudge, box.WorldTransform, out var small );
			check.Near( 0.125f, small.Position.Distance( box.WorldPosition ), 0.001f, "nudge minimum" );

			nudge.Mode = AlignActionMode.NudgeRotate;
			nudge.NudgeDirection = AlignNudgeDirection.Up;
			nudge.NudgeAngle = 90f;
			act( Connection.Local, nudge );
			check.Near( Rotation.FromYaw( 135 ).Forward, box.WorldRotation.Forward, 0.001f, "90 degree nudge capped at 45 around world up" );
			check.Near( new Vector3( 0, 0.25f, -0.25f ), box.WorldPosition, 0.0001f, "in place" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
