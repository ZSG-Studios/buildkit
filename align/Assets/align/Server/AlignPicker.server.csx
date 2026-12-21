/// <summary>
/// Host only. Turns a checked click into a construct: the hit itself, the object's bounding-box
/// centre, its nearest bone or attachment, or the finished midpoint, line or plane once enough
/// clicks are in.
/// </summary>
public static class AlignPicker
{
	/// <summary>
	/// Checks the click in <paramref name="request"/> and adds what it makes to the request's set.
	/// Returns null, or a refusal reason code.
	/// </summary>
	public static string Pick( AlignPickRequest request )
	{
		var policy = AlignServerHost.Policy();
		var set = request?.Constructs;
		var target = request?.Target;
		if ( set is null || !AlignGameItems.Allows( "align" ) ) return "align.refuse.unavailable";
		if ( !AlignRequestCheck.Known( request.Mode ) ) return "align.refuse.bad_setting";
		if ( !target.IsValid() ) return "align.refuse.no_target";
		if ( target.Tags.Has( "player" ) ) return "align.refuse.player";

		var isWorld = ToolMode.IsWorldObject( target );
		if ( !isWorld && AlignRequestCheck.Pending( target ) ) return "align.refuse.no_target";
		var hitTransform = target.WorldTransform.ToWorld( request.LocalHit );
		var hit = hitTransform.Position;
		var normal = AlignMath.Normalize( hitTransform.Rotation.Forward );
		if ( !AlignMath.IsFinite( hitTransform ) ) return "align.refuse.bad_point";
		if ( !policy.InReach( request.Eye, hit ) ) return "align.refuse.too_far";
		if ( !isWorld && !target.GetBounds().Grow( policy.BoundsSlack ).Contains( hit ) ) return "align.refuse.bad_point";

		set.Prune();
		var anchor = isWorld ? null : target;
		var mode = request.Mode;

		switch ( mode )
		{
			case AlignPickMode.HitPosition:
				return Add( set, AlignConstruct.Create( AlignConstructKind.Point, mode, anchor, hit, Vector3.Zero ) );

			case AlignPickMode.BoundsCenter:
				if ( isWorld ) return "align.refuse.no_bounds";
				var root = AlignMover.MovableRoot( target );
				var centre = root.WorldTransform.PointToWorld( root.GetLocalBounds().Center );
				return Add( set, AlignConstruct.Create( AlignConstructKind.Point, mode, root, centre, Vector3.Zero ) );

			case AlignPickMode.Bone:
				var bone = AlignModelPoints.NearestBone( target, hit );
				if ( bone is null ) return "align.refuse.no_bones";
				return Add( set, AlignConstruct.Create( AlignConstructKind.Point, mode, anchor, bone.Value, Vector3.Zero ) );

			case AlignPickMode.Attachment:
				var attachment = AlignModelPoints.NearestAttachment( target, hit );
				if ( attachment is null ) return "align.refuse.no_attachments";
				return Add( set, AlignConstruct.Create( AlignConstructKind.Point, mode, anchor, attachment.Value, Vector3.Zero ) );

			case AlignPickMode.LineHitNormal:
				if ( normal.IsNearlyZero() ) return "align.refuse.degenerate";
				return Add( set, AlignConstruct.Create( AlignConstructKind.Line, mode, anchor, hit, normal ) );

			case AlignPickMode.PlaneHitNormal:
				if ( normal.IsNearlyZero() ) return "align.refuse.degenerate";
				return Add( set, AlignConstruct.Create( AlignConstructKind.Plane, mode, anchor, hit, normal ) );

			case AlignPickMode.Midpoint:
			case AlignPickMode.LineTwoPoints:
			case AlignPickMode.PlaneThreePoints:
				return AddClick( set, mode, AlignConstruct.Create( AlignConstructKind.Point, mode, anchor, hit, Vector3.Zero ) );

			default:
				return "align.refuse.bad_setting";
		}
	}

	/// <summary>
	/// Adds a point at the average of every point in <paramref name="set"/>. It is attached to their
	/// object when they all share one, otherwise fixed in the world.
	/// </summary>
	public static string Average( AlignConstructSet set )
	{
		if ( set is null ) return "align.refuse.unavailable";

		set.Prune();
		var points = set.Items.Where( x => x.Kind == AlignConstructKind.Point ).ToList();
		if ( points.Count < 2 ) return "align.refuse.need_points";

		var centre = AlignMath.Average( points.Select( x => x.WorldOrigin() ).ToList() );
		return Add( set, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.Midpoint, SharedAnchor( points ), centre, Vector3.Zero ) );
	}

	static string AddClick( AlignConstructSet set, AlignPickMode mode, AlignConstruct click )
	{
		if ( set.Count >= AlignServerHost.Policy().ConstructCap ) return "align.refuse.full";

		var clicks = set.AddPending( mode, click );
		if ( clicks < AlignPickRules.ClicksNeeded( mode ) ) return null;

		var pending = set.Pending.ToList();
		set.ClearPending();

		var positions = pending.Select( x => x.WorldOrigin() ).ToList();
		var anchor = SharedAnchor( pending );

		switch ( mode )
		{
			case AlignPickMode.Midpoint:
				return Add( set, AlignConstruct.Create( AlignConstructKind.Point, mode, anchor, AlignMath.Midpoint( positions[0], positions[1] ), Vector3.Zero ) );

			case AlignPickMode.LineTwoPoints:
				var direction = AlignMath.Direction( positions[0], positions[1] );
				if ( direction.IsNearlyZero() ) return "align.refuse.degenerate";
				return Add( set, AlignConstruct.Create( AlignConstructKind.Line, mode, anchor, positions[0], direction ) );

			case AlignPickMode.PlaneThreePoints:
				var normal = AlignMath.PlaneNormal( positions[0], positions[1], positions[2] );
				if ( normal.IsNearlyZero() ) return "align.refuse.degenerate";
				return Add( set, AlignConstruct.Create( AlignConstructKind.Plane, mode, anchor, positions[0], normal ) );

			default:
				return "align.refuse.bad_setting";
		}
	}

	static string Add( AlignConstructSet set, AlignConstruct construct )
	{
		if ( set.Count >= AlignServerHost.Policy().ConstructCap ) return "align.refuse.full";

		// Bone and attachment positions come from the model, and averages from many points: none may be broken.
		if ( !AlignRequestCheck.Finite( construct.WorldOrigin() ) || !AlignRequestCheck.Finite( construct.WorldDirection() ) ) return "align.refuse.bad_point";

		set.Add( construct );
		return null;
	}

	/// <summary>
	/// The object every construct in <paramref name="constructs"/> is attached to, or null when they
	/// aren't all on the same one.
	/// </summary>
	static GameObject SharedAnchor( List<AlignConstruct> constructs )
	{
		var first = constructs.FirstOrDefault();
		if ( first is null || !first.Anchored || !first.Anchor.IsValid() ) return null;

		return constructs.All( x => x.Anchored && x.Anchor == first.Anchor ) ? first.Anchor : null;
	}
}
