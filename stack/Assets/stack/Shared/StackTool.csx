using Sandbox.UI;

/// <summary>
/// Place copies of a prop in a row, in any direction, with offsets, rotation, welds and a live ghost.
/// Primary stacks the prop under the crosshair, secondary turns to the next direction, reload resets
/// the offset and rotation. The host checks and places the stack (Server/StackServerHost.server.csx).
/// </summary>
[Title( "#stack.tool.name" )]
[Icon( "stacks" )]
[ClassName( "stack" )]
[Group( "#tool.group.building" )]
public sealed class StackTool : ToolMode, ICustomSettingsSheet
{

	/// <summary>
	/// The ghost shows at most this many copies, however many are asked for.
	/// </summary>
	public const int MaxGhosts = StackRequest.MaxCount;

	/// <summary>
	/// Stacks of up to this many copies put each copy in the undo entry itself, so undo listeners see
	/// the copies. Bigger stacks use one <see cref="StackUndoBundle"/>: Sandbox sends the owner their
	/// whole undo history for every object added to an entry, which for a big stack was one history per copy.
	/// </summary>
	public const int DirectUndoMax = 4;

	int count = 3;

	/// <summary>Clamp restored presets before the preview and the click read them.</summary>
	[Property, Range( 1, 10 ), Step( 1 ), Title( "#stack.setting.count" ), Group( "#stack.group.layout" ), Order( 0 )]
	public int Count { get => count; set => count = Math.Clamp( value, 1, StackRequest.MaxCount ); }

	/// <summary>
	/// Which way the stack grows.
	/// </summary>
	[Property, Title( "#stack.setting.direction" ), Group( "#stack.group.layout" ), Order( 1 )]
	public StackDirection Direction { get; set; } = StackDirection.Up;

	/// <summary>
	/// Whether direction and offset use the prop's axes or the world's.
	/// </summary>
	[Property, Title( "#stack.setting.space" ), Group( "#stack.group.layout" ), Order( 2 )]
	public StackSpace Space { get; set; } = StackSpace.Prop;

	/// <summary>
	/// Extra distance between copies (x forward, y left, z up).
	/// </summary>
	[Property, Title( "#stack.setting.offset" ), Group( "#stack.group.layout" ), Order( 3 )]
	public Vector3 Offset { get; set; }

	/// <summary>
	/// The rotation each copy gets (pitch, yaw, roll).
	/// </summary>
	[Property, Title( "#stack.setting.rotation" ), Group( "#stack.group.layout" ), Order( 4 )]
	public Angles Turn { get; set; }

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
		MoveGrid = StackOffsetGrid.Step( MoveGrid, 8f, StackRequest.MaxMoveGrid );
		TurnGrid = StackOffsetGrid.Step( TurnGrid, 15f, StackRequest.MaxTurnGrid );
		Offset = StackOffsetGrid.Move( Offset, GridLock ? MoveGrid : 0f );
		Turn = StackOffsetGrid.Rotate( Turn, GridLock ? TurnGrid : 0f );
	}

	/// <summary>
	/// Build the rotation up from copy to copy.
	/// </summary>
	[Property, Title( "#stack.setting.per_item" ), Group( "#stack.group.layout" ), Order( 5 )]
	public bool RotatePerItem { get; set; }

	/// <summary>
	/// Freeze the copies.
	/// </summary>
	[Property, Title( "#stack.setting.freeze" ), Group( "#stack.group.options" ), Order( 10 )]
	public bool Freeze { get; set; } = true;

	/// <summary>
	/// How the copies are welded.
	/// </summary>
	[Property, Title( "#stack.setting.weld" ), Group( "#stack.group.options" ), Order( 11 )]
	public StackWeld Weld { get; set; } = StackWeld.None;

	/// <summary>
	/// Neighbouring copies don't collide with each other.
	/// </summary>
	[Property, Title( "#stack.setting.nocollide" ), Group( "#stack.group.options" ), Order( 12 )]
	public bool NoCollide { get; set; }

	/// <summary>
	/// Copy the original's material.
	/// </summary>
	[Property, Title( "#stack.setting.copy_material" ), Group( "#stack.group.options" ), Order( 13 )]
	public bool CopyMaterial { get; set; } = true;

	/// <summary>
	/// Copy the original's colour.
	/// </summary>
	[Property, Title( "#stack.setting.copy_colour" ), Group( "#stack.group.options" ), Order( 14 )]
	public bool CopyColour { get; set; } = true;

	/// <summary>
	/// Copy the original's physics surface.
	/// </summary>
	[Property, Title( "#stack.setting.copy_physics" ), Group( "#stack.group.options" ), Order( 15 )]
	public bool CopyPhysics { get; set; } = true;

	/// <summary>
	/// The host's copies-per-stack limit (0: none), so the ghost can show copies past it in red.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public int HostMaxPerStack { get; set; }

	/// <summary>
	/// Copies of this tool's running stack still to be placed, set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public int Pending { get; set; }

	/// <summary>
	/// How many copies the running stack places in all, set by the host with <see cref="Pending"/>.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public int PendingTotal { get; set; }

	int undoGroup;

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#stack.tool.description";

	/// <summary>
	/// The progress of a running stack as numbers ("12/40"), which need no translation (Sandbox shows
	/// status text as is). Nothing otherwise: the hints carry the direction.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			var progress = StackToolText.Progress( Pending, PendingTotal );
			if ( progress is null ) return null;
			return new ToolStatus( progress );
		}
	}

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	protected override void OnStart()
	{
		base.OnStart();

		actions = !IsProxy;
	}

	public override string PrimaryAction => actions && StackRequest.Permitted( Weld, NoCollide ) ? StackToolText.StackHint( Pending ) : null;

	public override string SecondaryAction => actions && StackGameItems.Allows( "stack" ) ? StackToolText.DirectionHint( Direction ) : null;

	public override string ReloadAction => actions && StackGameItems.Allows( "stack" ) ? "#stack.hint.reset" : null;

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( !Networking.IsHost ) return;

		var limit = StackHost.Hooks().MaxPerStack();
		if ( HostMaxPerStack != limit ) HostMaxPerStack = limit;
	}

	/// <summary>
	/// The current settings as a layout.
	/// </summary>
	public StackLayout Layout()
	{
		NormalizeOffsets();
		return CurrentLayout();
	}

	StackLayout CurrentLayout()
	{
		return new StackLayout
		{
			Direction = Direction,
			Space = Space,
			Offset = Offset,
			Rotation = Turn,
			RotatePerItem = RotatePerItem
		};
	}

	/// <summary>Build the custom offset controls and the remaining tool settings.</summary>
	public void BuildSettingsSheet( Panel body )
	{
		if ( !StackGameItems.Allows( "stack" ) )
		{
			body.AddChild<Label>().Text = "#stack.refuse.unavailable";
			return;
		}
		body.AddChild<StackSettingsSheet>().Bind( this );
	}

	/// <summary>
	/// The crosshair is valid over a prop the player may use when the count is within the host's limit
	/// and no stack of theirs is still being placed (the host refuses the rest). The ghost shows where
	/// the copies will go.
	/// </summary>
	public override void OnControl()
	{
		if ( !StackGameItems.Allows( "stack" ) )
		{
			IsValidState = false;
			return;
		}
		var select = TraceSelect();
		var source = select.IsValid() ? StackSource.Find( select.GameObject ) : null;
		IsValidState = StackRequest.Permitted( Weld, NoCollide ) && CanStack( source is not null, Count, HostMaxPerStack, Pending ) && !Leaving( source )
			&& OwnableExtensions.HasAccess( source, Connection.Local );

		var placements = GhostPlacements( source );
		if ( placements is not null ) DrawGhosts( source, placements );

		base.OnControl();

		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnStack();
		if ( Input.Pressed( "attack2" ) ) OnNextDirection();
		if ( Input.Pressed( "reload" ) ) OnReset();
	}

	/// <summary>
	/// Whether a click would be worth sending: there is a prop to stack, the count is at least 1 and
	/// within the host's limit (<paramref name="hostMax"/>, 0: none), and no stack is still being placed
	/// (<paramref name="pending"/> copies to come). Ownership is checked separately.
	/// </summary>
	public static bool CanStack( bool hasSource, int count, int hostMax, int pending )
		=> hasSource && count >= 1 && count <= StackRequest.PlayerLimit( hostMax ) && pending <= 0;

	StackLayout ghostLayout;
	Transform ghostPose;
	BBox ghostBounds;
	List<Transform> ghosts;

	/// <summary>Cache geometry only. A lost aim ends the preview without retaining the prop.</summary>
	public IReadOnlyList<Transform> GhostPlacements( GameObject source )
	{
		if ( !source.IsValid() || !StackRequest.Permitted( Weld, NoCollide ) )
		{
			ghosts = null;
			ghostLayout = null;
			return null;
		}

		NormalizeOffsets();
		var pose = source.WorldTransform;
		var bounds = StackSource.Bounds( source );
		var copies = Math.Min( Count, MaxGhosts );
		if ( ghosts is not null && ghosts.Count == copies &&
			ghostPose.Position == pose.Position && ghostPose.Rotation == pose.Rotation && ghostPose.Scale == pose.Scale &&
			ghostBounds.Mins == bounds.Mins && ghostBounds.Maxs == bounds.Maxs &&
			ghostLayout.Direction == Direction && ghostLayout.Space == Space && ghostLayout.RotatePerItem == RotatePerItem &&
			ghostLayout.Offset == Offset && ghostLayout.Rotation == Turn ) return ghosts;

		var layout = CurrentLayout();
		ghosts = StackPlacement.PlaceAll( layout, pose, bounds, copies );
		ghostLayout = layout;
		ghostPose = pose;
		ghostBounds = bounds;
		return ghosts;
	}

	/// <summary>Redraw every frame with current host limits, even when geometry is unchanged.</summary>
	void DrawGhosts( GameObject source, IReadOnlyList<Transform> placements )
	{
		for ( int i = 0; i < placements.Count; i++ )
		{
			var valid = (HostMaxPerStack <= 0 || i < HostMaxPerStack) && StackPlacement.InWorld( placements[i] );
			DebugOverlay.GameObject( source, color: StackLook.Ghost( valid ), transform: placements[i] );
		}
	}

	void OnStack()
	{
		// The host refuses a second stack while one runs; don't send the click.
		if ( Pending > 0 || !StackRequest.Permitted( Weld, NoCollide ) ) return;

		var select = TraceSelect();
		if ( !select.IsValid() || StackSource.Find( select.GameObject ) is null ) return;

		NormalizeOffsets();
		Stack( select.GameObject, Count, (int)Direction, (int)Space, Offset, Turn, RotatePerItem,
			Freeze, (int)Weld, NoCollide, CopyMaterial, CopyColour, CopyPhysics );
		ShootEffects( select );
	}

	void OnNextDirection()
	{
		Direction = StackToolText.Next( Direction );
	}

	void OnReset()
	{
		Offset = Vector3.Zero;
		Turn = Angles.Zero;
	}

	/// <summary>
	/// Owner → host: stack the prop behind <paramref name="target"/>. Every value is clamped by
	/// <see cref="StackRequest.From"/>; <see cref="Act"/> does the rest and a refusal is sent as one line.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Stack( GameObject target, int count, int direction, int space, Vector3 offset, Angles turn, bool rotatePerItem,
		bool freeze, int weld, bool noCollide, bool copyMaterial, bool copyColour, bool copyPhysics )
	{
		var caller = Rpc.Caller;
		var request = StackRequest.From( count, direction, space, offset, turn, rotatePerItem,
			freeze, weld, noCollide, copyMaterial, copyColour, copyPhysics );

		var refusal = Act( caller, target, request );
		if ( refusal is not null ) StackRefuse.Send( caller, refusal.Reason, refusal.Tokens );
	}

	/// <summary>
	/// Host: one stack action for <paramref name="caller"/>, the tool's owner. Fires the tool action
	/// (listeners may cancel it), checks the target is theirs, then hands the clamped request to the
	/// host hook. The copies go into one undo entry: each copy itself for up to <see cref="DirectUndoMax"/>
	/// copies, one <see cref="StackUndoBundle"/> for more (undoing it removes them all, and stops a stack
	/// still being placed). When the stack ends its
	/// copies are tracked and the post tool action fires. Returns null when the stack was queued, or why
	/// not (a <see cref="StackRefusal.Quiet"/> one when a listener cancelled it).
	/// </summary>
	public StackRefusal Act( Connection caller, GameObject target, StackRequest request )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return StackRefusal.Quiet();
		if ( Leaving( target ) ) return StackRefusal.Of( "stack.refuse.no_target" );
		if ( !MayTarget( caller, target ) ) return StackRefusal.Of( "stack.refuse.not_yours" );

		if ( StackHost.Hooks().Host is null || request is null ) return StackRefusal.Of( "stack.refuse.unavailable" );

		var group = ++undoGroup;
		var undo = new StackUndoTarget { Group = group };
		var events = new StackToolJobCallbacks( undo, IsPresent, OnSpawned, OnFinished ).Bind();

		var refusal = StackHost.Hooks().Start( new StackStart { Caller = caller, Target = target, Request = request, Events = events } );
		if ( refusal is null )
		{
			Pending = request.Count;
			PendingTotal = request.Count;

			// A big stack is one hidden bundle in the undo history: one history update, not one per copy.
			if ( request.Count > DirectUndoMax )
			{
				undo.Bundle = StackUndoBundle.Create( Scene );
				undo.Bundle.OwnerId = caller.Id;
				undo.Bundle.Filling = true;
				AddUndoObject( undo.Bundle.GameObject, "#stack.undo", group );
			}
		}
		return refusal;
	}

	/// <summary>
	/// What <see cref="ToolMode.CanTarget(GameObject)"/> checks, for an explicit caller: nothing aimed at,
	/// or something the caller may use.
	/// </summary>
	static bool MayTarget( Connection caller, GameObject target ) => !target.IsValid() || OwnableExtensions.HasAccess( target, caller );

	/// <summary>
	/// Whether <paramref name="target"/> belongs to something on its way out: its root is flagged
	/// NotSaved, whoever set the flag — a copy waiting in Stack's or another addon's removal queue, but
	/// also a map or game prop some other system flagged NotSaved. It isn't a target
	/// (<c>stack.refuse.no_target</c>).
	/// </summary>
	public static bool Leaving( GameObject target )
		=> target.IsValid() && ( target.IsDestroyed || ( target.Root.Flags & GameObjectFlags.NotSaved ) != 0 );

	/// <summary>
	/// Whether the tool and its player are still here to hear about the stack.
	/// </summary>
	bool IsPresent() => this.IsValid() && Player.IsValid();

	void OnSpawned( GameObject copy, int remaining, StackUndoTarget undo )
	{
		if ( !IsPresent() ) return;

		if ( undo.Bundle is null ) AddUndoObject( copy, "#stack.undo", undo.Group );
		else undo.Bundle.Add( copy );

		Pending = remaining;
	}

	// The stack can end ticks after the click, by which time the tool or its player may be gone.
	void OnFinished( List<GameObject> copies, StackUndoTarget undo )
	{
		if ( undo.Bundle.IsValid() ) undo.Bundle.Filling = false;
		if ( !this.IsValid() ) return;

		Pending = 0;
		PendingTotal = 0;
		if ( !Player.IsValid() || copies.Count == 0 ) return;

		Track( copies.ToArray() );
		FirePostToolAction( ToolInput.Primary );
	}
}

/// <summary>
/// One queued tool action. Keep its original undo target across ticks, including the
/// bundle that the tool attaches after admission. Bind named methods instead of closures.
/// </summary>
public sealed class StackToolJobCallbacks
{
	readonly StackUndoTarget undo;
	readonly System.Func<bool> present;
	readonly System.Action<GameObject, int, StackUndoTarget> spawned;
	readonly System.Action<List<GameObject>, StackUndoTarget> finished;

	public StackToolJobCallbacks( StackUndoTarget undo, System.Func<bool> present,
		System.Action<GameObject, int, StackUndoTarget> spawned, System.Action<List<GameObject>, StackUndoTarget> finished )
	{
		this.undo = undo;
		this.present = present;
		this.spawned = spawned;
		this.finished = finished;
	}

	/// <summary>
	/// Leave per-batch accounting to the host. The tool receives each copy and the final list.
	/// </summary>
	public StackJobEvents Bind() => new StackJobEvents
	{
		Alive = Alive,
		Spawned = Spawned,
		Finished = Finished
	};

	bool Alive() => present() && undo.IsOpen();

	void Spawned( GameObject copy, int remaining ) => spawned( copy, remaining, undo );

	void Finished( List<GameObject> copies ) => finished( copies, undo );
}
