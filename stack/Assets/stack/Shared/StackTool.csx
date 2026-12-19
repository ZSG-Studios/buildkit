/// <summary>
/// Place copies of a prop in a row, in any direction, with offsets, rotation, welds and a live ghost.
/// Primary stacks the prop under the crosshair, secondary turns to the next direction, reload resets
/// the offset and rotation. The host checks and places the stack (Server/StackServerHost.server.csx).
/// </summary>
[Title( "#stack.tool.name" )]
[Icon( "stacks" )]
[ClassName( "stack" )]
[Group( "#tool.group.building" )]
public sealed class StackTool : ToolMode
{

	/// <summary>
	/// The ghost shows at most this many copies, however many are asked for.
	/// </summary>
	public const int MaxGhosts = 50;

	/// <summary>
	/// How many copies to place.
	/// </summary>
	[Property, Range( 1, 100 ), Step( 1 ), Title( "#stack.setting.count" ), Group( "#stack.group.layout" ), Order( 0 )]
	public int Count { get; set; } = 3;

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

	int undoGroup;

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#stack.tool.description";

	/// <summary>
	/// The count and direction, or the copies still to come while a stack is placed.
	/// </summary>
	public override ToolStatus? Status => Pending > 0
		? new ToolStatus( Game.Language.GetPhrase( "stack.status.pending", new() { { "left", Pending.ToString() } } ) )
		: new ToolStatus( Game.Language.GetPhrase( "stack.status.count", new()
		{
			{ "count", Count.ToString() },
			{ "direction", Game.Language.GetPhrase( StackToolText.DirectionKey( Direction ) ) }
		} ) );

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#stack.hint.stack", OnStack );
		RegisterAction( ToolInput.Secondary, () => "#stack.hint.direction", OnNextDirection );
		RegisterAction( ToolInput.Reload, () => "#stack.hint.reset", OnReset );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( !Networking.IsHost ) return;

		var max = StackHost.Hooks().MaxPerStack;
		var limit = max is null ? 0 : max();
		if ( HostMaxPerStack != limit ) HostMaxPerStack = limit;
	}

	/// <summary>
	/// The current settings as a layout.
	/// </summary>
	public StackLayout Layout() => new()
	{
		Direction = Direction,
		Space = Space,
		Offset = Offset,
		Rotation = Turn,
		RotatePerItem = RotatePerItem
	};

	/// <summary>
	/// The crosshair is valid over a prop when the count is within the host's limit. The ghost shows
	/// where the copies will go.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		var source = select.IsValid() ? StackSource.Find( select.GameObject ) : null;
		var withinLimit = HostMaxPerStack <= 0 || Count <= HostMaxPerStack;
		IsValidState = source is not null && Count >= 1 && withinLimit;

		if ( source is not null ) DrawGhosts( source );

		base.OnControl();
	}

	/// <summary>
	/// One tinted ghost of the prop per copy (up to <see cref="MaxGhosts"/>). Copies past the host's
	/// limit are tinted invalid.
	/// </summary>
	void DrawGhosts( GameObject source )
	{
		var placements = StackPlacement.PlaceAll( Layout(), source.WorldTransform, StackSource.Bounds( source ), Math.Min( Count, MaxGhosts ) );
		for ( int i = 0; i < placements.Count; i++ )
		{
			var valid = (HostMaxPerStack <= 0 || i < HostMaxPerStack) && StackPlacement.InWorld( placements[i] );
			DebugOverlay.GameObject( source, color: StackLook.Ghost( valid ), transform: placements[i] );
		}
	}

	void OnStack()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || StackSource.Find( select.GameObject ) is null ) return;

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
	/// Host: checks and queues a stack of the prop behind <paramref name="target"/>. Every value is
	/// clamped by <see cref="StackRequest.From"/>, and the policy is applied by the host hook.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void Stack( GameObject target, int count, int direction, int space, Vector3 offset, Angles turn, bool rotatePerItem,
		bool freeze, int weld, bool noCollide, bool copyMaterial, bool copyColour, bool copyPhysics )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !CanTarget( target ) )
		{
			StackRefuse.Send( caller, "stack.refuse.not_yours" );
			return;
		}

		var start = StackHost.Hooks().Start;
		if ( start is null )
		{
			StackRefuse.Send( caller, "stack.refuse.unavailable" );
			return;
		}

		var request = StackRequest.From( count, direction, space, offset, turn, rotatePerItem,
			freeze, weld, noCollide, copyMaterial, copyColour, copyPhysics );
		var group = ++undoGroup;

		var events = new StackJobEvents
		{
			Alive = () => this.IsValid() && Player.IsValid(),
			Spawned = ( GameObject copy, int remaining ) =>
			{
				AddUndoObject( copy, "#stack.undo", group );
				Pending = remaining;
			},
			Finished = ( List<GameObject> copies ) =>
			{
				Pending = 0;
				if ( copies.Count == 0 ) return;

				Track( copies.ToArray() );
				FirePostToolAction( ToolInput.Primary );
			}
		};

		var refusal = start( new StackStart { Caller = caller, Target = target, Request = request, Events = events } );

		if ( refusal is not null )
			StackRefuse.Send( caller, refusal.Reason, refusal.Tokens );
		else
			Pending = request.Count;
	}
}
