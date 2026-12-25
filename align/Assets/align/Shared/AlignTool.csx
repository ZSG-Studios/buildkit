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
	Connection sentOwner;
	int sentVersion;
	string sentSnapshot;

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
	[Property, Group( "#align.group.lines" ), Title( "#align.setting.rotate_angle" ), Order( 22 ), Range( -180, 180 ), Step( 0.5f )]
	public float RotateAngle { get; set; } = 90f;

	/// <summary>
	/// Snap to grid: grid size in units.
	/// </summary>
	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_size" ), Order( 30 ), Range( 0.125f, 64 ), Step( 0.125f )]
	public float GridSize { get; set; } = 8f;

	/// <summary>
	/// Snap to grid: angle step in degrees, 0 keeps the angles.
	/// </summary>
	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_angle" ), Order( 31 ), Range( 0, 90 ), Step( 1 )]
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

	/// <summary>Snap the movement and rotation offsets to their own grids.</summary>
	[Property]
	public bool GridLock { get; set; }

	/// <summary>Offset spacing in world units.</summary>
	[Property]
	public float MoveGrid { get; set; } = 8f;

	/// <summary>Offset rotation spacing in degrees.</summary>
	[Property]
	public float TurnGrid { get; set; } = 15f;

	/// <summary>Apply the same bounds and grid to edited values and loaded presets.</summary>
	public void NormalizeOffsets()
	{
		MoveGrid = AlignOffsetGrid.Step( MoveGrid, 8f, 32f );
		TurnGrid = AlignOffsetGrid.Step( TurnGrid, 15f, 90f );
		OffsetPosition = AlignOffsetGrid.Move( OffsetPosition, GridLock ? MoveGrid : 0f );
		OffsetAngles = AlignOffsetGrid.Rotate( OffsetAngles, GridLock ? TurnGrid : 0f );
	}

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
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_step" ), Order( 51 ), Range( 0.125f, 16 ), Step( 0.125f )]
	public float NudgeStep { get; set; } = 1f;

	/// <summary>
	/// Nudge rotate: degrees per click.
	/// </summary>
	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_angle" ), Order( 52 ), Range( 0.5f, 45 ), Step( 0.5f )]
	public float NudgeAngle { get; set; } = 1f;

	/// <summary>
	/// The construct list and the settings, in the tool's settings sheet.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		if ( !AlignGameItems.Allows( "align" ) )
		{
			body.AddChild<Label>().Text = "#align.refuse.unavailable";
			return;
		}
		body.AddChild<AlignConstructSheet>().Bind( this );
	}

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	protected override void OnStart()
	{
		base.OnStart();

		actions = !IsProxy;
	}

	public override string PrimaryAction => actions && AlignActionRequest.Permitted( Action ) ? AlignPickRules.ActionHint( Action ) : null;

	public override string SecondaryAction => actions && AlignGameItems.Allows( "align" )
		? AlignPickRules.PickHint( PickMode, constructs.PendingMode == PickMode ? constructs.Pending.Count : 0 ) : null;

	public override string ReloadAction => actions ? ClearHint() : null;

	/// <summary>
	/// Whether there is anything for reload to clear: a construct or a pending click.
	/// </summary>
	public bool HasConstructs => constructs.Count + constructs.Pending.Count > 0;

	/// <summary>
	/// The reload hint: "Clear" while there is something to clear, otherwise none.
	/// </summary>
	public string ClearHint() => HasConstructs && AlignGameItems.Allows( "align" ) ? "#align.hint.clear" : null;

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
		if ( !AlignGameItems.Allows( "align" ) )
		{
			IsValidState = false;
			return;
		}
		var select = TraceSelect();
		IsValidState = AlignActionRequest.Permitted( Action ) && CanAim( select, Connection.Local );

		var source = SourceIndex();
		AlignConstructDraw.Draw( Scene, constructs, source, TargetIndex( source ) );

		base.OnControl();

		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnApply();
		if ( Input.Pressed( "attack2" ) ) OnPick();
		if ( Input.Pressed( "reload" ) ) OnClear();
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
		if ( !AlignActionRequest.Permitted( Action ) ) return;
		var select = TraceSelect();
		if ( !select.IsValid() || select.IsWorld ) return;

		NormalizeOffsets();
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

		if ( !Player.IsValid() )
		{
			AlignRefuse.Send( caller, "align.refuse.no_player" );
			return;
		}

		// Only the host supplies the player's eye. Trusted host actions have no selection ray.
		var reason = RunAction( caller, new AlignActionRequest
		{
			Mode = mode,
			Target = point.GameObject,
			Eye = Player.EyeTransform.Position,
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

		var result = AlignHost.Hooks().Act( caller, request );
		if ( result is null ) return "align.refuse.unavailable";

		SendConstructs( caller );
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
		if ( !Player.IsValid() )
		{
			AlignRefuse.Send( caller, "align.refuse.no_player" );
			return;
		}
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
		var eye = Player.IsValid() ? Player.EyeTransform.Position : WorldPosition;
		var reason = AlignHost.Hooks().Pick( caller, new AlignPickRequest { Mode = mode, Target = target, LocalHit = localHit, Eye = eye, Constructs = constructs } );
		SendConstructs( caller );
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
		var reason = AlignHost.Hooks().Average( caller, constructs );
		SendConstructs( caller );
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

		var reason = AlignHost.Hooks().Edit( caller );
		if ( reason is not null )
		{
			AlignRefuse.Send( caller, reason );
			return false;
		}

		var changed = HasConstructs;
		if ( clear ) constructs.Clear();
		else changed = constructs.RemoveAt( index );

		if ( changed ) SendConstructs( caller );
		FirePostToolAction( ToolInput.Reload );
		return true;
	}

	/// <summary>
	/// Host: send changed constructs, including pruning on a refused action. An anchor can
	/// move without a version change. Its world snapshot matters to clients outside its PVS.
	/// </summary>
	void SendConstructs( Connection caller )
	{
		if ( !Networking.IsActive || !Networking.IsHost || caller == Connection.Local ) return;

		var same = sentOwner == caller && sentVersion == constructs.Version;
		if ( same && sentSnapshot is null ) return;
		var snapshot = AlignConstructCodec.Encode( constructs );
		if ( same && sentSnapshot == snapshot ) return;

		sentOwner = caller;
		sentVersion = constructs.Version;
		sentSnapshot = constructs.Items.Any( x => x.Anchored ) || constructs.Pending.Any( x => x.Anchored )
			? snapshot : null;
		ReceiveConstructs( snapshot );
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

		// The script engine refuses Scene.Directory.FindByGuid, so look the ids up in one pass over the scene.
		var byId = new Dictionary<Guid, GameObject>();
		foreach ( var x in Scene.GetAllObjects( false ) ) byId[x.Id] = x;

		AlignConstructCodec.Decode( data, ( Guid id ) => byId.GetValueOrDefault( id ), constructs );
	}
}
