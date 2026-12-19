/// <summary>
/// Wire components together so they can drive each other.
/// Phase 0 placeholder: clicking an object asks the host whether Circuit may act on it.
/// </summary>
[Title( "#circuit.tool.name" )]
[Icon( "cable" )]
[ClassName( "circuit_wire" )]
[Group( "#circuit.group" )]
public sealed class CircuitWireTool : ToolMode
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.description";

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#circuit.hint.probe", OnProbe );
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
		CircuitLook.Crosshair( painter, crosshair, IsValidState );
	}

	void OnProbe()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		Probe( select );
	}

	/// <summary>
	/// Asks the host whether Circuit may act on the selected object, and tells the player.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void Probe( SelectionPoint point )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !CanTarget( point ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var host = CircuitHost.Current;
		var reason = host is null ? "circuit.refuse.unavailable" : host.Probe( caller, point.GameObject );
		if ( reason is not null )
		{
			CircuitRefuse.Send( caller, reason );
			return;
		}

		Sandbox.UI.Notices.SendLocalizedNotice( caller, "check_circle", CircuitLook.Accent, "#circuit.ready",
			new() { { "name", point.GameObject.Name } }, 3 );

		FirePostToolAction( ToolInput.Primary );
	}
}
