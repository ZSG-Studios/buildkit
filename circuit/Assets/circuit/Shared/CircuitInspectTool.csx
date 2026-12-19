/// <summary>
/// Shows a Circuit component's live port values in the tool panel: aim at it, or press primary
/// fire to pin it so its values stay up while looking elsewhere. Reload unpins.
/// </summary>
[Title( "#circuit.tool.inspect.name" )]
[Icon( "troubleshoot" )]
[ClassName( "circuit_inspect" )]
[Group( "#circuit.group" )]
public sealed class CircuitInspectTool : ToolMode
{
	CircuitComponent hovered;
	CircuitComponent pinned;
	readonly CircuitWatcher watcher = new();

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.inspect.description";

	/// <summary>
	/// The pinned component, or null.
	/// </summary>
	public CircuitComponent Pinned => pinned;

	/// <summary>
	/// The component whose values are shown: the one aimed at, else the pinned one.
	/// </summary>
	public CircuitComponent Shown => hovered.IsValid() ? hovered : Pinned.IsValid() ? Pinned : null;

	/// <summary>
	/// The shown component's live values (numbers and port ids only: ToolStatus text isn't
	/// translated, so the component's name stays out of it).
	/// </summary>
	public override ToolStatus? Status => Shown is { } shown ? new ToolStatus( shown.Readout ) : null;

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => PinHint( hovered, pinned ), OnPin );
		RegisterAction( ToolInput.Reload, () => pinned.IsValid() ? "#circuit.hint.unpin" : null, () => pinned = null );
	}

	/// <summary>
	/// The primary hint: nothing when not aiming at a component, Unpin over the pinned one, else Pin.
	/// </summary>
	public static string PinHint( CircuitComponent hovered, CircuitComponent pinned )
	{
		if ( !hovered.IsValid() ) return null;
		return hovered == pinned ? "#circuit.hint.unpin" : "#circuit.hint.pin";
	}

	/// <summary>
	/// Valid over a Circuit component. Marks the pinned one with the accent colour.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		hovered = select.IsValid() ? select.GameObject.GetComponentInParent<CircuitComponent>() : null;
		IsValidState = hovered.IsValid();

		if ( Pinned.IsValid() ) DebugOverlay.Sphere( new Sphere( Pinned.WorldPosition, 6 ), CircuitLook.Accent );
		if ( watcher.Due( Shown, Time.NowDouble ) ) Watch( watcher.Watching );

		base.OnControl();
	}

	void OnPin()
	{
		if ( !hovered.IsValid() ) return;

		pinned = pinned == hovered ? null : hovered;
	}

	/// <summary>
	/// Tells the host this player's tool now watches <paramref name="target"/> (null: nothing), so
	/// it sends this player that component's readout. Rate limited on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Watch( Component target )
	{
		CircuitHost.Hooks().Watch?.Invoke( Rpc.Caller, target as CircuitComponent );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();

		if ( !IsProxy ) CircuitWirePrefs.State().ToolsOut++;
	}

	protected override void OnDisabled()
	{
		if ( !IsProxy && CircuitWirePrefs.State().ToolsOut > 0 ) CircuitWirePrefs.State().ToolsOut--;
		if ( watcher.Watching is not null && !IsProxy ) Watch( null );
		watcher.Forget();

		base.OnDisabled();
	}
}
