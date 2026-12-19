/// <summary>
/// Facts about pick modes and actions that both the tool and the host need: how many clicks a pick
/// takes, what it makes, which constructs an action uses, and the hint phrases.
/// </summary>
public static class AlignPickRules
{
	/// <summary>
	/// How many clicks a pick mode needs.
	/// </summary>
	public static int ClicksNeeded( AlignPickMode mode ) => mode switch
	{
		AlignPickMode.Midpoint => 2,
		AlignPickMode.LineTwoPoints => 2,
		AlignPickMode.PlaneThreePoints => 3,
		_ => 1
	};

	/// <summary>
	/// The kind of construct a pick mode makes.
	/// </summary>
	public static AlignConstructKind Makes( AlignPickMode mode ) => mode switch
	{
		AlignPickMode.LineTwoPoints => AlignConstructKind.Line,
		AlignPickMode.LineHitNormal => AlignConstructKind.Line,
		AlignPickMode.PlaneHitNormal => AlignConstructKind.Plane,
		AlignPickMode.PlaneThreePoints => AlignConstructKind.Plane,
		_ => AlignConstructKind.Point
	};

	/// <summary>
	/// The kind of construct an action starts from, or null when it needs none.
	/// </summary>
	public static AlignConstructKind? SourceKind( AlignActionMode mode ) => mode switch
	{
		AlignActionMode.MoveToPoint => AlignConstructKind.Point,
		AlignActionMode.AlignLines => AlignConstructKind.Line,
		AlignActionMode.RotateAroundLine => AlignConstructKind.Line,
		AlignActionMode.Mirror => AlignConstructKind.Plane,
		_ => null
	};

	/// <summary>
	/// The kind of construct an action goes to, or null when it needs none.
	/// </summary>
	public static AlignConstructKind? TargetKind( AlignActionMode mode ) => mode switch
	{
		AlignActionMode.MoveToPoint => AlignConstructKind.Point,
		AlignActionMode.AlignLines => AlignConstructKind.Line,
		_ => null
	};

	/// <summary>
	/// The primary-fire hint for an action.
	/// </summary>
	public static string ActionHint( AlignActionMode mode ) => mode switch
	{
		AlignActionMode.MoveToPoint => "#align.hint.move",
		AlignActionMode.AlignLines => "#align.hint.align",
		AlignActionMode.RotateAroundLine => "#align.hint.rotate",
		AlignActionMode.Mirror => "#align.hint.mirror",
		AlignActionMode.SnapToGrid => "#align.hint.snap",
		AlignActionMode.Offset => "#align.hint.offset",
		_ => "#align.hint.nudge"
	};

	/// <summary>
	/// The secondary-fire hint for a pick mode, given how many clicks of it are already in. Mid-way
	/// through a multi-click pick it asks for the next point (scripts can't fill in phrase tokens, and
	/// Sandbox shows tool status text as is, so the progress lives in the hint).
	/// </summary>
	public static string PickHint( AlignPickMode mode, int pendingClicks )
	{
		if ( pendingClicks > 0 && pendingClicks < ClicksNeeded( mode ) )
			return pendingClicks == 1 ? "#align.hint.pick_second" : "#align.hint.pick_third";

		return KindHint( Makes( mode ) );
	}

	static string KindHint( AlignConstructKind kind ) => kind switch
	{
		AlignConstructKind.Line => "#align.hint.pick_line",
		AlignConstructKind.Plane => "#align.hint.pick_plane",
		_ => "#align.hint.pick_point"
	};
}
