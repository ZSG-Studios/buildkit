/// <summary>
/// Host only. Checks an action request, works out where the object goes with <see cref="AlignMath"/>,
/// and moves it with an undo marker.
/// </summary>
public static class AlignActions
{
	/// <summary>
	/// Performs <paramref name="request"/> for <paramref name="caller"/>. Ownership was checked by the
	/// tool (FireToolAction, CanTarget) before this runs.
	/// </summary>
	public static AlignActionResult Act( Connection caller, AlignActionRequest request )
	{
		if ( request?.Constructs is null ) return AlignActionResult.Refuse( "align.refuse.unavailable" );
		if ( !AlignRequestCheck.Known( request ) ) return AlignActionResult.Refuse( "align.refuse.bad_setting" );
		var mode = request.Mode;
		if ( !AlignActionRequest.Permitted( mode ) ) return AlignActionResult.Refuse( "align.refuse.unavailable" );

		var clicked = request.Target;
		var target = AlignMover.MovableRoot( clicked );
		if ( !target.IsValid() ) return AlignActionResult.Refuse( "align.refuse.no_target" );
		if ( ToolMode.IsWorldObject( target ) ) return AlignActionResult.Refuse( "align.refuse.world" );
		if ( target.Tags.Has( "player" ) ) return AlignActionResult.Refuse( "align.refuse.player" );

		// A prop waiting in another addon's removal queue is already gone as far as players can tell.
		if ( AlignRequestCheck.Pending( target ) ) return AlignActionResult.Refuse( "align.refuse.no_target" );

		// The tool's CanTarget checked the clicked object; what moves is its root, so check that too.
		if ( !OwnableExtensions.HasAccess( target, caller ) ) return AlignActionResult.Refuse( "align.refuse.not_yours" );

		var policy = AlignServerHost.Policy();
		if ( request.Eye is Vector3 eye && !policy.InReach( eye, target.WorldPosition ) ) return AlignActionResult.Refuse( "align.refuse.too_far" );
		// Resolve against the slot numbers the player saw. Resolve skips dead anchors
		// for auto picks and rejects them for explicit picks. Compact only afterwards.
		var reason = Solve( request, target.WorldTransform, out var result );
		request.Constructs.Prune();
		if ( reason is not null ) return AlignActionResult.Refuse( reason );
		if ( !AlignMath.IsFinite( result ) ) return AlignActionResult.Refuse( "align.refuse.degenerate" );
		if ( !(result.Position.Distance( target.WorldPosition ) <= Math.Min( 512f, policy.MaxMoveDistance )) ) return AlignActionResult.Refuse( "align.refuse.too_far" );

		// Check both identities at commit. Construct anchors are read-only references.
		if ( !OwnableExtensions.HasAccess( clicked, caller ) ||
			!AlignBuildGuard.Allows( caller, target, false ) ||
			(clicked != target && !AlignBuildGuard.Allows( caller, clicked, false )) )
			return AlignActionResult.Refuse( "align.refuse.not_yours" );
		if ( !clicked.IsValid() || clicked.IsDestroyed || !target.IsValid() || target.IsDestroyed ||
			request.Target != clicked || AlignMover.MovableRoot( clicked ) != target || AlignRequestCheck.Pending( target ) )
			return AlignActionResult.Refuse( "align.refuse.no_target" );
		// A game callback can change its restrictions during authorization.
		if ( request.Mode != mode || !AlignActionRequest.Permitted( mode ) )
			return AlignActionResult.Refuse( "align.refuse.unavailable" );
		var marker = AlignMover.Move( caller, target, result );
		return new AlignActionResult { UndoMarker = marker.GameObject, UndoName = UndoName( request.Mode ), Moved = target };
	}

	/// <summary>
	/// Where <paramref name="current"/> goes for <paramref name="request"/>, with every client value
	/// clamped by the policy. Returns null, or a refusal reason code when the constructs it needs
	/// aren't there.
	/// </summary>
	public static string Solve( AlignActionRequest request, Transform current, out Transform result )
	{
		var policy = AlignServerHost.Policy();
		var set = request.Constructs;
		result = current;

		switch ( request.Mode )
		{
			case AlignActionMode.MoveToPoint:
			{
				var from = set.Resolve( AlignConstructKind.Point, request.SourceSlot );
				var to = set.Resolve( AlignConstructKind.Point, request.TargetSlot, from );
				if ( from is null || to is null ) return "align.refuse.need_points";

				result = AlignMath.MovePointToPoint( current, from.WorldOrigin(), to.WorldOrigin() );
				return null;
			}

			case AlignActionMode.AlignLines:
			{
				var from = set.Resolve( AlignConstructKind.Line, request.SourceSlot );
				var to = set.Resolve( AlignConstructKind.Line, request.TargetSlot, from );
				if ( from is null || to is null ) return "align.refuse.need_lines";

				var direction = request.ReverseLine ? -to.WorldDirection() : to.WorldDirection();
				result = AlignMath.AlignLineToLine( current, from.WorldOrigin(), from.WorldDirection(), to.WorldOrigin(), direction, request.MoveOntoLine );
				return null;
			}

			case AlignActionMode.RotateAroundLine:
			{
				var axis = set.Resolve( AlignConstructKind.Line, request.SourceSlot );
				if ( axis is null ) return "align.refuse.need_line";

				result = AlignMath.RotateAroundLine( current, axis.WorldOrigin(), axis.WorldDirection(), ClampAngle( request.RotateAngle ) );
				return null;
			}

			case AlignActionMode.Mirror:
			{
				var plane = set.Resolve( AlignConstructKind.Plane, request.SourceSlot );
				if ( plane is null ) return "align.refuse.need_plane";

				result = AlignMath.Mirror( current, plane.WorldOrigin(), plane.WorldDirection() );
				return null;
			}

			case AlignActionMode.SnapToGrid:
			{
				var maxGrid = Math.Clamp( Finite( policy.MaxGrid, 64f ), 0.125f, 64f );
				var minGrid = Math.Clamp( Finite( policy.MinGrid, 0.125f ), 0.125f, maxGrid );
				var grid = Math.Clamp( Finite( request.GridSize, minGrid ), minGrid, maxGrid );
				var angle = Math.Clamp( Finite( request.GridAngle, 0f ), 0f, 90f );
				result = AlignMath.SnapToGrid( current, grid, angle );
				return null;
			}

			case AlignActionMode.Offset:
			{
				var offset = ClampOffset( request.OffsetPosition, policy.OffsetCap );
				var angles = request.OffsetAngles;
				angles = new Angles( ClampAngle( angles.pitch ), ClampAngle( angles.yaw ), ClampAngle( angles.roll ) );
				result = AlignMath.Offset( current, offset, angles, request.Space );
				return null;
			}

			case AlignActionMode.NudgeMove:
			{
				var step = Math.Min( policy.OffsetCap, Math.Clamp( Finite( request.NudgeStep, 1f ), 0.125f, 16f ) );
				result = AlignMath.NudgeMove( current, request.NudgeDirection, step, request.Space );
				return null;
			}

			case AlignActionMode.NudgeRotate:
			{
				result = AlignMath.NudgeRotate( current, request.NudgeDirection, Math.Clamp( Finite( request.NudgeAngle, 1f ), 0.5f, 45f ), request.Space );
				return null;
			}

			default:
				return "align.refuse.bad_setting";
		}
	}

	/// <summary>
	/// The undo entry title for an action.
	/// </summary>
	public static string UndoName( AlignActionMode mode ) => mode switch
	{
		AlignActionMode.MoveToPoint => "#align.undo.move",
		AlignActionMode.AlignLines => "#align.undo.align",
		AlignActionMode.RotateAroundLine => "#align.undo.rotate",
		AlignActionMode.Mirror => "#align.undo.mirror",
		AlignActionMode.SnapToGrid => "#align.undo.snap",
		AlignActionMode.Offset => "#align.undo.offset",
		_ => "#align.undo.nudge"
	};

	/// <summary>
	/// An angle from the client, kept within half a turn either way.
	/// </summary>
	public static float ClampAngle( float degrees ) => Math.Clamp( Finite( degrees, 0f ), -180f, 180f );

	/// <summary>
	/// An offset from the client, each axis kept within ±<paramref name="max"/>.
	/// </summary>
	public static Vector3 ClampOffset( Vector3 offset, float max ) => new(
		Math.Clamp( Finite( offset.x, 0f ), -max, max ),
		Math.Clamp( Finite( offset.y, 0f ), -max, max ),
		Math.Clamp( Finite( offset.z, 0f ), -max, max ) );

	static float Finite( float value, float fallback ) => float.IsFinite( value ) ? value : fallback;
}
