/// <summary>
/// Copy, save and paste whole contraptions.
/// Phase 0 placeholder: clicking an object asks the host whether Blueprint may act on it.
/// </summary>
[Title( "#blueprint.tool.name" )]
[Icon( "architecture" )]
[ClassName( "blueprint" )]
[Group( "#tool.group.building" )]
public sealed class BlueprintTool : ToolMode
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#blueprint.tool.description";

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#blueprint.hint.probe", OnProbe );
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
		BlueprintLook.Crosshair( painter, crosshair, IsValidState );
	}

	void OnProbe()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		Probe( select );
	}

	/// <summary>
	/// Asks the host whether Blueprint may act on the selected object, and tells the player.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void Probe( SelectionPoint point )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !CanTarget( point ) )
		{
			BlueprintRefuse.Send( caller, "blueprint.refuse.not_yours" );
			return;
		}

		var host = BlueprintHost.Current;
		var reason = host is null ? "blueprint.refuse.unavailable" : host.Probe( caller, point.GameObject );
		if ( reason is not null )
		{
			BlueprintRefuse.Send( caller, reason );
			return;
		}

		Sandbox.UI.Notices.SendLocalizedNotice( caller, "check_circle", BlueprintLook.Accent, "#blueprint.ready",
			new() { { "name", point.GameObject.Name } }, 3 );

		FirePostToolAction( ToolInput.Primary );
	}
}
