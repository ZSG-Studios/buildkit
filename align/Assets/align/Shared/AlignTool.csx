/// <summary>
/// Move, rotate and mirror props precisely using points, lines and planes.
/// Phase 0 placeholder: clicking an object asks the host whether Align may act on it.
/// </summary>
[Title( "#align.tool.name" )]
[Icon( "straighten" )]
[ClassName( "align" )]
[Group( "#tool.group.building" )]
public sealed class AlignTool : ToolMode
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#align.tool.description";

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#align.hint.probe", OnProbe );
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

	void OnProbe()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		Probe( select );
	}

	/// <summary>
	/// Asks the host whether Align may act on the selected object, and tells the player.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void Probe( SelectionPoint point )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !CanTarget( point ) )
		{
			AlignRefuse.Send( caller, "align.refuse.not_yours" );
			return;
		}

		var probe = AlignHost.Hooks().Probe;
		var reason = probe is null ? "align.refuse.unavailable" : probe( caller, point.GameObject );
		if ( reason is not null )
		{
			AlignRefuse.Send( caller, reason );
			return;
		}

		Sandbox.UI.Notices.SendLocalizedNotice( caller, "check_circle", AlignLook.Accent, "#align.ready",
			new() { { "name", point.GameObject.Name } }, 3 );

		FirePostToolAction( ToolInput.Primary );
	}
}
