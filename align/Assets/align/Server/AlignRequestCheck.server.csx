/// <summary>
/// Host only. Checks values a client sends that clamping can't fix. An RPC carries an enum as a plain number, so a
/// modified client can send one that names no value; the host refuses those instead of letting a
/// switch fall through to its default branch. Positions must also be real numbers.
/// </summary>
public static class AlignRequestCheck
{
	/// <summary>
	/// Whether <paramref name="mode"/> is one of the pick modes.
	/// </summary>
	public static bool Known( AlignPickMode mode ) => mode >= AlignPickMode.HitPosition && mode <= AlignPickMode.PlaneThreePoints;

	/// <summary>
	/// Whether <paramref name="mode"/> is one of the actions.
	/// </summary>
	public static bool Known( AlignActionMode mode ) => mode >= AlignActionMode.MoveToPoint && mode <= AlignActionMode.NudgeRotate;

	/// <summary>
	/// Whether <paramref name="space"/> is prop or world.
	/// </summary>
	public static bool Known( AlignSpace space ) => space >= AlignSpace.Local && space <= AlignSpace.World;

	/// <summary>
	/// Whether <paramref name="direction"/> is one of the six nudge directions.
	/// </summary>
	public static bool Known( AlignNudgeDirection direction ) => direction >= AlignNudgeDirection.Forward && direction <= AlignNudgeDirection.Down;

	/// <summary>
	/// Whether every enum in an action request names a real value. The space and direction are checked
	/// whatever the action, so a request is either wholly valid or refused.
	/// </summary>
	public static bool Known( AlignActionRequest request )
		=> request is not null && Known( request.Mode ) && Known( request.Space ) && Known( request.NudgeDirection );

	/// <summary>
	/// Whether every axis of <paramref name="v"/> is a real number (scripts can't call Vector3.IsValid).
	/// </summary>
	public static bool Finite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	/// <summary>
	/// Whether <paramref name="clicked"/> belongs to a root that is on its way out: flagged
	/// <see cref="GameObjectFlags.NotSaved"/> by something other than Align. Every Buildkit removal
	/// queue flags the roots it holds that way, so a prop waiting in another addon's queue can't be
	/// picked or moved. Align's own undo markers (tagged <c>align_undo</c>) don't count. Checks the
	/// scene root and the networked root the action would move.
	/// </summary>
	public static bool Pending( GameObject clicked )
	{
		if ( !clicked.IsValid() ) return false;

		return Foreign( clicked.Root ) || Foreign( AlignMover.MovableRoot( clicked ) );
	}

	static bool Foreign( GameObject root )
		=> root.IsValid() && ( root.Flags & GameObjectFlags.NotSaved ) != 0 && !root.Tags.Has( "align_undo" );
}
