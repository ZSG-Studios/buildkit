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
	/// The shown component's name and live values.
	/// </summary>
	public override ToolStatus? Status => Shown is { } shown ? new ToolStatus( NameOf( shown ), shown.Readout ) : null;

	/// <summary>
	/// A component's name as the catalogue has it, or its object's name.
	/// </summary>
	public static string NameOf( CircuitComponent component )
	{
		return CircuitCatalog.Find( component.CatalogId )?.Title ?? component.GameObject.Name;
	}

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#circuit.hint.pin", OnPin );
		RegisterAction( ToolInput.Reload, () => "#circuit.hint.unpin", () => pinned = null );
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

		base.OnControl();
	}

	void OnPin()
	{
		if ( !hovered.IsValid() ) return;

		pinned = pinned == hovered ? null : hovered;
	}
}
