/// <summary>
/// Place copies of a prop in a row, in any direction.
/// Phase 0 placeholder: clicking an object asks the host whether Stack may act on it.
/// </summary>
[Title( "#stack.tool.name" )]
[Icon( "stacks" )]
[ClassName( "stack" )]
[Group( "#tool.group.building" )]
public sealed class StackTool : ToolMode
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#stack.tool.description";

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#stack.hint.probe", OnProbe );
	}

	/// <summary>
	/// The crosshair is valid over any object that isn't the world.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = select.IsValid() && !select.IsWorld;

		base.OnControl();
	}

	public override void DrawHud( Painter painter, Vector2 crosshair )
	{
		StackLook.Crosshair( painter, crosshair, IsValidState );
	}

	void OnProbe()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		Probe( select );
	}

	/// <summary>
	/// Asks the host whether Stack may act on the selected object, and tells the player.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void Probe( SelectionPoint point )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !CanTarget( point ) )
		{
			StackRefuse.Send( caller, "stack.refuse.not_yours" );
			return;
		}

		var host = StackHost.Current;
		var reason = host is null ? "stack.refuse.unavailable" : host.Probe( caller, point.GameObject );
		if ( reason is not null )
		{
			StackRefuse.Send( caller, reason );
			return;
		}

		Sandbox.UI.Notices.SendLocalizedNotice( caller, "check_circle", StackLook.Accent, "#stack.ready",
			new() { { "name", point.GameObject.Name } }, 3 );

		FirePostToolAction( ToolInput.Primary );
	}
}
