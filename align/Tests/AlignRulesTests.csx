/// <summary>
/// The pick and action rules the tool and host share, and the host hooks being plugged in.
/// </summary>
public static class AlignRulesTests
{
	public static string Run()
	{
		var check = new AlignCheck();

		var hooks = AlignHost.Hooks();
		check.True( hooks.Pick is not null, "pick hook set on the host" );
		check.True( hooks.Average is not null, "average hook set on the host" );
		check.True( hooks.Act is not null, "act hook set on the host" );

		check.Equal( 1, AlignPickRules.ClicksNeeded( AlignPickMode.HitPosition ), "hit is one click" );
		check.Equal( 2, AlignPickRules.ClicksNeeded( AlignPickMode.Midpoint ), "midpoint is two" );
		check.Equal( 2, AlignPickRules.ClicksNeeded( AlignPickMode.LineTwoPoints ), "two-point line is two" );
		check.Equal( 3, AlignPickRules.ClicksNeeded( AlignPickMode.PlaneThreePoints ), "three-point plane is three" );

		check.Equal( AlignConstructKind.Point, AlignPickRules.Makes( AlignPickMode.Bone ), "bones make points" );
		check.Equal( AlignConstructKind.Line, AlignPickRules.Makes( AlignPickMode.LineHitNormal ), "hit normal line" );
		check.Equal( AlignConstructKind.Plane, AlignPickRules.Makes( AlignPickMode.PlaneThreePoints ), "three-point plane" );

		check.Equal( AlignConstructKind.Point, AlignPickRules.SourceKind( AlignActionMode.MoveToPoint ), "move starts from a point" );
		check.Equal( AlignConstructKind.Line, AlignPickRules.SourceKind( AlignActionMode.RotateAroundLine ), "rotate uses a line" );
		check.Equal( AlignConstructKind.Plane, AlignPickRules.SourceKind( AlignActionMode.Mirror ), "mirror uses a plane" );
		check.True( AlignPickRules.SourceKind( AlignActionMode.SnapToGrid ) is null, "snap uses none" );
		check.True( AlignPickRules.TargetKind( AlignActionMode.Mirror ) is null, "mirror has no target" );
		check.Equal( AlignConstructKind.Line, AlignPickRules.TargetKind( AlignActionMode.AlignLines ), "align goes to a line" );

		check.Equal( "#align.hint.mirror", AlignPickRules.ActionHint( AlignActionMode.Mirror ), "mirror hint" );
		check.Equal( "#align.hint.nudge", AlignPickRules.ActionHint( AlignActionMode.NudgeRotate ), "nudge hint" );
		check.Equal( "#align.hint.pick_plane", AlignPickRules.PickHint( AlignPickMode.PlaneHitNormal, 0 ), "plane pick hint" );
		check.Equal( "#align.hint.pick_second", AlignPickRules.PickHint( AlignPickMode.LineTwoPoints, 1 ), "second click of a line" );
		check.Equal( "#align.hint.pick_third", AlignPickRules.PickHint( AlignPickMode.PlaneThreePoints, 2 ), "third click of a plane" );
		check.Equal( "#align.hint.pick_point", AlignPickRules.PickHint( AlignPickMode.HitPosition, 1 ), "single-click modes ignore stray clicks" );
		check.Equal( "#align.undo.nudge", AlignActions.UndoName( AlignActionMode.NudgeMove ), "nudge undo title" );

		check.Near( 360f, AlignActions.ClampAngle( 1e6f ), 0.0001f, "angles clamp to a full turn" );
		check.Near( 0f, AlignActions.ClampAngle( float.NaN ), 0.0001f, "NaN angle is zero" );
		check.Near( new Vector3( 4, -4, 0 ), AlignActions.ClampOffset( new Vector3( 9, -9, float.PositiveInfinity ), 4 ), 0.0001f, "offset clamp" );

		// A refusal line can be sent (it shows as a notice for the local player).
		AlignRefuse.Send( Connection.Local, "align.refuse.full" );
		AlignRefuse.Send( null, "align.refuse.full" );
		check.True( true, "sending refusals doesn't throw" );

		return check.Result();
	}
}
