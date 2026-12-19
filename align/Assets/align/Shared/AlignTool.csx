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
	[Property, Group( "#align.group.pick" ), Title( "#align.setting.pick" )]
	public AlignPickMode PickMode { get; set; } = AlignPickMode.HitPosition;

	/// <summary>
	/// What primary fire does.
	/// </summary>
	[Property, Group( "#align.group.action" ), Title( "#align.setting.action" )]
	public AlignActionMode Action { get; set; } = AlignActionMode.MoveToPoint;

	/// <summary>
	/// The construct the action starts from (move from, line to turn, rotation axis, mirror plane). 0 picks the first that fits.
	/// </summary>
	[Property, Group( "#align.group.action" ), Title( "#align.setting.source" ), Range( 0, 64 ), Step( 1 )]
	public int SourceSlot { get; set; }

	/// <summary>
	/// The construct the action goes to (move to, line to align with). 0 picks the next that fits after the source.
	/// </summary>
	[Property, Group( "#align.group.action" ), Title( "#align.setting.target" ), Range( 0, 64 ), Step( 1 )]
	public int TargetSlot { get; set; }

	/// <summary>
	/// Align lines: also slide the source line onto the target line.
	/// </summary>
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.move_onto" )]
	public bool MoveOntoLine { get; set; } = true;

	/// <summary>
	/// Align lines: point the source line against the target line instead of along it.
	/// </summary>
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.reverse" )]
	public bool ReverseLine { get; set; }

	/// <summary>
	/// Rotate around line: degrees per click.
	/// </summary>
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.rotate_angle" ), Range( -360, 360 ), Step( 0.5f )]
	public float RotateAngle { get; set; } = 90f;

	/// <summary>
	/// Snap to grid: grid size in units.
	/// </summary>
	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_size" ), Range( 0.125f, 1024 ), Step( 0.125f )]
	public float GridSize { get; set; } = 8f;

	/// <summary>
	/// Snap to grid: angle step in degrees, 0 keeps the angles.
	/// </summary>
	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_angle" ), Range( 0, 180 ), Step( 1 )]
	public float GridAngle { get; set; } = 15f;

	/// <summary>
	/// Offset: distance to move.
	/// </summary>
	[Property, Group( "#align.group.offset" ), Title( "#align.setting.offset_position" )]
	public Vector3 OffsetPosition { get; set; }

	/// <summary>
	/// Offset: angles to turn.
	/// </summary>
	[Property, Group( "#align.group.offset" ), Title( "#align.setting.offset_angles" )]
	public Angles OffsetAngles { get; set; }

	/// <summary>
	/// Offset and nudges: the prop's axes or the world's.
	/// </summary>
	[Property, Group( "#align.group.offset" ), Title( "#align.setting.space" )]
	public AlignSpace Space { get; set; } = AlignSpace.Local;

	/// <summary>
	/// Nudges: the axis to move along or turn around.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_direction" )]
	public AlignNudgeDirection NudgeDirection { get; set; } = AlignNudgeDirection.Up;

	/// <summary>
	/// Nudge move: units per click.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_step" ), Range( 0.01f, 256 ), Step( 0.01f )]
	public float NudgeStep { get; set; } = 1f;

	/// <summary>
	/// Nudge rotate: degrees per click.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_angle" ), Range( 0.01f, 180 ), Step( 0.01f )]
	public float NudgeAngle { get; set; } = 1f;

	/// <summary>
	/// The construct list and the settings, in the tool's settings sheet.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild<AlignConstructSheet>().Bind( this );
	}

	/// <summary>
	/// The number of constructs, and the progress of a multi-click pick.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			var count = Game.Language.GetPhrase( "align.status.count", new() { { "count", constructs.Count.ToString() } } );
			var needed = AlignPickRules.ClicksNeeded( constructs.PendingMode );
			var pending = constructs.Pending.Count == 0 ? null
				: Game.Language.GetPhrase( "align.status.pending", new() { { "count", constructs.Pending.Count.ToString() }, { "needed", needed.ToString() } } );

			return new ToolStatus( count, pending );
		}
	}

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => AlignPickRules.ActionHint( Action ), OnApply );
		RegisterAction( ToolInput.Secondary, () => AlignPickRules.PickHint( PickMode ), OnPick );
		RegisterAction( ToolInput.Reload, () => "#align.hint.clear", OnClear );
	}

	/// <summary>
	/// The crosshair is valid over an object primary fire could move, and the constructs are drawn.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = select.IsValid() && !select.IsWorld;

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
		ClearConstructs();
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void Apply( SelectionPoint point, AlignActionMode mode, int sourceSlot, int targetSlot, bool moveOntoLine, bool reverseLine,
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
		var act = AlignHost.Hooks().Act;
		var result = act is null ? null : act( caller, request );
		if ( result is null ) return "align.refuse.unavailable";

		SendConstructs();
		if ( result.Reason is not null ) return result.Reason;

		if ( result.UndoMarker.IsValid() && Player.IsValid() )
			AddUndoObject( result.UndoMarker, result.UndoName );

		return null;
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void Pick( SelectionPoint point, AlignPickMode mode )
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
		var caller = Rpc.Caller;
		var reason = RunAverage( caller );
		if ( reason is not null ) AlignRefuse.Send( caller, reason );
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
		if ( constructs.RemoveAt( index ) ) SendConstructs();
	}

	/// <summary>
	/// Removes every construct and pending click.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void ClearConstructs()
	{
		constructs.Clear();
		SendConstructs();
	}

	/// <summary>
	/// Host: sends the owner a copy of the constructs.
	/// </summary>
	void SendConstructs()
	{
		if ( !Networking.IsHost && Networking.IsActive ) return;

		ReceiveConstructs( AlignConstructCodec.Encode( constructs ) );
	}

	[Rpc.Owner]
	void ReceiveConstructs( string data )
	{
		// The host already holds the real list.
		if ( Networking.IsHost || !Networking.IsActive ) return;

		AlignConstructCodec.Decode( data, ( Guid id ) => Scene.Directory.FindByGuid( id ), constructs );
	}
}
