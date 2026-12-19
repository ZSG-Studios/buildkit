using Sandbox.UI;

/// <summary>
/// Move, rotate and mirror props precisely using points, lines and planes.
/// Secondary fire picks constructs, primary fire applies the chosen action to the prop under the
/// crosshair, reload clears the constructs. The constructs live on the host and are copied to
/// the owner, who sees them drawn in the world and listed in the settings sheet.
/// </summary>
[Title( "#align.tool.name" )]
[Icon( "straighten" )]
[ClassName( "align" )]
[Group( "#tool.group.building" )]
public sealed class AlignTool : ToolMode, ICustomSettingsSheet
{
	/// <summary>
	/// The highest slot number the settings accept.
	/// </summary>
	public const int MaxSlot = 64;

	readonly AlignConstructSet constructs = new();

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#align.tool.description";

	/// <summary>
	/// This player's constructs. Authoritative on the host, a copy on the owning client.
	/// </summary>
	public AlignConstructSet Constructs => constructs;

	/// <summary>
	/// What secondary fire picks.
	/// </summary>
	[Property, Group( "#align.group.pick" ), Title( "#align.setting.pick" ), Order( 0 )]
	public AlignPickMode PickMode { get; set; } = AlignPickMode.HitPosition;

	/// <summary>
	/// What primary fire does.
	/// </summary>
	[Property, Group( "#align.group.action" ), Title( "#align.setting.action" ), Order( 10 )]
	public AlignActionMode Action { get; set; } = AlignActionMode.MoveToPoint;

	/// <summary>
	/// The construct the action starts from (move from, line to turn, rotation axis, mirror plane). 0 picks the first that fits.
	/// </summary>
	[Property, Group( "#align.group.action" ), Title( "#align.setting.source" ), Order( 11 ), Range( 0, 64 ), Step( 1 )]
	public int SourceSlot { get; set; }

	/// <summary>
	/// The construct the action goes to (move to, line to align with). 0 picks the next that fits after the source.
	/// </summary>
	[Property, Group( "#align.group.action" ), Title( "#align.setting.target" ), Order( 12 ), Range( 0, 64 ), Step( 1 )]
	public int TargetSlot { get; set; }

	/// <summary>
	/// Align lines: also slide the source line onto the target line.
	/// </summary>
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.move_onto" ), Order( 20 )]
	public bool MoveOntoLine { get; set; } = true;

	/// <summary>
	/// Align lines: point the source line against the target line instead of along it.
	/// </summary>
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.reverse" ), Order( 21 )]
	public bool ReverseLine { get; set; }

	/// <summary>
	/// Rotate around line: degrees per click.
	/// </summary>
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.rotate_angle" ), Order( 22 ), Range( -360, 360 ), Step( 0.5f )]
	public float RotateAngle { get; set; } = 90f;

	/// <summary>
	/// Snap to grid: grid size in units.
	/// </summary>
	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_size" ), Order( 30 ), Range( 0.125f, 1024 ), Step( 0.125f )]
	public float GridSize { get; set; } = 8f;

	/// <summary>
	/// Snap to grid: angle step in degrees, 0 keeps the angles.
	/// </summary>
	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_angle" ), Order( 31 ), Range( 0, 180 ), Step( 1 )]
	public float GridAngle { get; set; } = 15f;

	/// <summary>
	/// Offset: distance to move.
	/// </summary>
	[Property, Group( "#align.group.offset" ), Title( "#align.setting.offset_position" ), Order( 40 )]
	public Vector3 OffsetPosition { get; set; }

	/// <summary>
	/// Offset: angles to turn.
	/// </summary>
	[Property, Group( "#align.group.offset" ), Title( "#align.setting.offset_angles" ), Order( 41 )]
	public Angles OffsetAngles { get; set; }

	/// <summary>
	/// Offset and nudges: the prop's axes or the world's.
	/// </summary>
	[Property, Group( "#align.group.offset" ), Title( "#align.setting.space" ), Order( 42 )]
	public AlignSpace Space { get; set; } = AlignSpace.Local;

	/// <summary>
	/// Nudges: the axis to move along or turn around.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_direction" ), Order( 50 )]
	public AlignNudgeDirection NudgeDirection { get; set; } = AlignNudgeDirection.Up;

	/// <summary>
	/// Nudge move: units per click.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_step" ), Order( 51 ), Range( 0.01f, 256 ), Step( 0.01f )]
	public float NudgeStep { get; set; } = 1f;

	/// <summary>
	/// Nudge rotate: degrees per click.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_angle" ), Order( 52 ), Range( 0.01f, 180 ), Step( 0.01f )]
	public float NudgeAngle { get; set; } = 1f;

	/// <summary>
	/// The construct list and the settings, in the tool's settings sheet.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild<AlignConstructSheet>().Bind( this );
	}

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => AlignPickRules.ActionHint( Action ), OnApply );
		RegisterAction( ToolInput.Secondary, () => AlignPickRules.PickHint( PickMode, constructs.PendingMode == PickMode ? constructs.Pending.Count : 0 ), OnPick );
		RegisterAction( ToolInput.Reload, () => ClearHint(), OnClear );
	}

	/// <summary>
	/// Whether there is anything for reload to clear: a construct or a pending click.
	/// </summary>
	public bool HasConstructs => constructs.Count + constructs.Pending.Count > 0;

	/// <summary>
	/// The reload hint: "Clear" while there is something to clear, otherwise none.
	/// </summary>
	public string ClearHint() => HasConstructs ? "#align.hint.clear" : null;

	/// <summary>
	/// Whether primary fire could move what <paramref name="select"/> points at, for
	/// <paramref name="viewer"/>: not the map, not a player (the host refuses those), and something
	/// the viewer may change. Drives the crosshair.
	/// </summary>
	public static bool CanAim( SelectionPoint select, Connection viewer )
	{
		return select.IsValid() && !select.IsWorld && !select.IsPlayer && OwnableExtensions.HasAccess( select.GameObject, viewer );
	}

	/// <summary>
	/// The crosshair is valid over an object primary fire could move (see <see cref="CanAim"/>), and
	/// the constructs are drawn.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = CanAim( select, Connection.Local );

		var source = SourceIndex();
		AlignConstructDraw.Draw( Scene, constructs, source, TargetIndex( source ) );

		base.OnControl();
	}

	/// <summary>
	/// The list index of the construct the current action would start from, or -1.
	/// </summary>
	public int SourceIndex()
	{
		var kind = AlignPickRules.SourceKind( Action );
		return kind is null ? -1 : constructs.ResolveIndex( kind.Value, SourceSlot );
	}

	/// <summary>
	/// The list index of the construct the current action would go to, or -1.
	/// </summary>
	public int TargetIndex( int sourceIndex )
	{
		var kind = AlignPickRules.TargetKind( Action );
		return kind is null ? -1 : constructs.ResolveIndex( kind.Value, TargetSlot, sourceIndex );
	}

	void OnApply()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || select.IsWorld ) return;

		Apply( select, Action, SourceSlot, TargetSlot, MoveOntoLine, ReverseLine, RotateAngle, GridSize, GridAngle,
			OffsetPosition, OffsetAngles, Space, NudgeDirection, NudgeStep, NudgeAngle );
		ShootEffects( select );
	}

	void OnPick()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		Pick( select, PickMode );
		ShootEffects( select );
	}

	void OnClear()
	{
		// Nothing to clear: don't spend a request or fire a reload tool action.
		if ( !HasConstructs ) return;

		ClearConstructs();
	}

	/// <summary>
	/// Owner → host: perform an action on the clicked object with these settings.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Apply( SelectionPoint point, AlignActionMode mode, int sourceSlot, int targetSlot, bool moveOntoLine, bool reverseLine,
		float rotateAngle, float gridSize, float gridAngle, Vector3 offsetPosition, Angles offsetAngles, AlignSpace space,
		AlignNudgeDirection nudgeDirection, float nudgeStep, float nudgeAngle )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !CanTarget( point ) )
		{
			AlignRefuse.Send( caller, "align.refuse.not_yours" );
			return;
		}

		var reason = RunAction( caller, new AlignActionRequest
		{
			Mode = mode,
			Target = point.GameObject,
			Constructs = constructs,
			SourceSlot = Math.Clamp( sourceSlot, 0, MaxSlot ),
			TargetSlot = Math.Clamp( targetSlot, 0, MaxSlot ),
			MoveOntoLine = moveOntoLine,
			ReverseLine = reverseLine,
			RotateAngle = rotateAngle,
			GridSize = gridSize,
			GridAngle = gridAngle,
			OffsetPosition = offsetPosition,
			OffsetAngles = offsetAngles,
			Space = space,
			NudgeDirection = nudgeDirection,
			NudgeStep = nudgeStep,
			NudgeAngle = nudgeAngle
		} );

		if ( reason is not null )
		{
			AlignRefuse.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>
	/// Host: performs an action through the host hook and adds its undo entry. Returns null, or a
	/// refusal reason code. The caller has already passed FireToolAction and CanTarget.
	/// </summary>
	public string RunAction( Connection caller, AlignActionRequest request )
	{
		// Without a player there is no undo history to add the entry to, so don't move anything.
		if ( !Player.IsValid() ) return "align.refuse.no_player";

		var act = AlignHost.Hooks().Act;
		var result = act is null ? null : act( caller, request );
		if ( result is null ) return "align.refuse.unavailable";

		SendConstructs();
		if ( result.Reason is not null ) return result.Reason;

		if ( result.UndoMarker.IsValid() )
			AddUndoObject( result.UndoMarker, result.UndoName );

		return null;
	}

	/// <summary>
	/// Owner → host: turn a click into a construct.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Pick( SelectionPoint point, AlignPickMode mode )
	{
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		// Picking only reads the clicked object, so anyone's prop (or the map) can be a reference.
		var caller = Rpc.Caller;
		var reason = RunPick( caller, mode, point.GameObject, point.LocalTransform );
		if ( reason is not null )
		{
			AlignRefuse.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Host: turns a click into a construct through the host hook and sends the owner the new list.
	/// Returns null, or a refusal reason code.
	/// </summary>
	public string RunPick( Connection caller, AlignPickMode mode, GameObject target, Transform localHit )
	{
		var pick = AlignHost.Hooks().Pick;
		if ( pick is null ) return "align.refuse.unavailable";

		var eye = Player.IsValid() ? Player.EyeTransform.Position : WorldPosition;
		var reason = pick( caller, new AlignPickRequest { Mode = mode, Target = target, LocalHit = localHit, Eye = eye, Constructs = constructs } );
		SendConstructs();
		return reason;
	}

	/// <summary>
	/// Adds a point at the average of every point. Called from the settings sheet.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void AverageConstructs()
	{
		// Adding a construct is a pick, so a host game sees it as secondary fire.
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		var reason = RunAverage( caller );
		if ( reason is not null )
		{
			AlignRefuse.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Host: adds a point at the average of every point through the host hook. Returns null, or a
	/// refusal reason code.
	/// </summary>
	public string RunAverage( Connection caller )
	{
		var average = AlignHost.Hooks().Average;
		if ( average is null ) return "align.refuse.unavailable";

		var reason = average( caller, constructs );
		SendConstructs();
		return reason;
	}

	/// <summary>
	/// Removes the construct at a list index. Called from the settings sheet.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void RemoveConstruct( int index )
	{
		EditConstructs( Rpc.Caller, false, index );
	}

	/// <summary>
	/// Removes every construct and pending click.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void ClearConstructs()
	{
		EditConstructs( Rpc.Caller, true, -1 );
	}

	/// <summary>
	/// Host: clears the construct list, or removes the construct at <paramref name="index"/>, for
	/// <paramref name="caller"/>. Goes through the host game's tool-action events (as reload) and the
	/// host's rate limit, then sends the owner the new list. Returns whether it was allowed to run.
	/// </summary>
	public bool EditConstructs( Connection caller, bool clear, int index )
	{
		if ( !FireToolAction( ToolInput.Reload ) ) return false;

		var admit = AlignHost.Hooks().Edit;
		var reason = admit is null ? "align.refuse.unavailable" : admit( caller );
		if ( reason is not null )
		{
			AlignRefuse.Send( caller, reason );
			return false;
		}

		var changed = true;
		if ( clear ) constructs.Clear();
		else changed = constructs.RemoveAt( index );

		if ( changed ) SendConstructs();
		FirePostToolAction( ToolInput.Reload );
		return true;
	}

	/// <summary>
	/// Host: sends the owner a copy of the constructs.
	/// </summary>
	void SendConstructs()
	{
		if ( !Networking.IsHost && Networking.IsActive ) return;

		ReceiveConstructs( AlignConstructCodec.Encode( constructs ) );
	}

	/// <summary>
	/// Host → owner: the owner's copy of the constructs. Only the host may send it, so another client
	/// can't show this player a made-up list; <see cref="AlignConstructCodec.Decode"/> also caps its size.
	/// </summary>
	[Rpc.Owner( NetFlags.HostOnly )]
	void ReceiveConstructs( string data )
	{
		// The host already holds the real list.
		if ( Networking.IsHost || !Networking.IsActive ) return;

		AlignConstructCodec.Decode( data, ( Guid id ) => Scene.Directory.FindByGuid( id ), constructs );
	}
}
