using Sandbox.UI;

/// <summary>
/// Shows a Circuit component's live port values in the tool panel: aim at it, or press primary
/// fire to pin it so its values stay up while looking elsewhere. Reload unpins. The settings
/// pane lists the shown part's ports with their live values.
/// </summary>
[Title( "#circuit.tool.inspect.name" )]
[Icon( "troubleshoot" )]
[ClassName( "circuit_inspect" )]
[Group( "#circuit.group" )]
public sealed class CircuitInspectTool : ToolMode, ICustomSettingsSheet
{
	CircuitComponent hovered;
	CircuitComponent pinned;
	readonly CircuitWatcher watcher = new();

	/// <summary>
	/// Whether the pane follows the aimed part (on), or lists only the pinned one (off). Not
	/// [Hide]: Sandbox's Tools tab builds a tool's settings sheet only when the tool has a
	/// visible [Property] row or a [Button] method (ToolsTab.HasSettings), and this is the
	/// Inspect tool's one — the pane replaces the property rows (ICustomSettingsSheet), so it
	/// still never shows as a row there. It persists like every tool property.
	/// </summary>
	[Property, Title( "#circuit.setting.follow" )]
	public bool FollowAim { get; set; } = true;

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
	/// The part the settings pane lists: the aimed one while <see cref="FollowAim"/> is on, else
	/// only the pinned one.
	/// </summary>
	public CircuitComponent SheetPart => FollowAim ? Shown : Pinned;

	/// <summary>
	/// The shown component's live values (numbers and port ids only: ToolStatus text isn't
	/// translated, so the component's name stays out of it).
	/// </summary>
	public override ToolStatus? Status => Shown is { } shown ? new ToolStatus( shown.Readout ) : null;

	/// <summary>
	/// The pane: the shown part's ports with their live values.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild( new CircuitInspectToolSheet( this ) );
	}

	/// <summary>
	/// Aims the tool at <paramref name="point"/> without a trace — what <see cref="OnControl"/>
	/// does each frame, for tests.
	/// </summary>
	public void Aim( ToolMode.SelectionPoint point )
	{
		hovered = point.IsValid() ? point.GameObject.GetComponentInParent<CircuitComponent>() : null;
	}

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
