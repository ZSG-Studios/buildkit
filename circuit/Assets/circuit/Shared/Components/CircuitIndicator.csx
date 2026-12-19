/// <summary>
/// Display: tints itself between its "off" colour at the off value and its "on" colour at the on
/// value, following A. A is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.component.indicator" ), Icon( "emoji_objects" )]
public sealed class CircuitIndicator : CircuitComponent
{
	float offValue;
	float onValue = 1;
	Color offColor = new Color( 0.9f, 0.2f, 0.15f );
	Color onColor = new Color( 0.2f, 0.9f, 0.3f );
	Color shown;

	/// <summary>
	/// The value shown fully in the "off" colour.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => offValue;
		set
		{
			offValue = Clean( value, -1000000, 1000000, 0 );
			Refresh();
		}
	}

	/// <summary>
	/// The value shown fully in the "on" colour.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => onValue;
		set
		{
			onValue = Clean( value, -1000000, 1000000, 1 );
			Refresh();
		}
	}

	/// <summary>
	/// The colour at the off value.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.off_color" )]
	public Color OffColor
	{
		get => offColor;
		set => offColor = value;
	}

	/// <summary>
	/// The colour at the on value.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.on_color" )]
	public Color OnColor
	{
		get => onColor;
		set => onColor = value;
	}

	/// <summary>
	/// Where A sits between the off value (0) and the on value (1). Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public float Level { get; set; }

	/// <summary>
	/// The value shown, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A { get => (float)Number( "A" ); set => Receive( "A", value ); }

	/// <summary>
	/// The colour for the current level.
	/// </summary>
	public Color Current => Color.Lerp( OffColor, OnColor, Level );

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Number );
	}

	protected override void Evaluate()
	{
		var span = (double)OnValue - OffValue;
		var level = span == 0 ? (Number( "A" ) >= OnValue ? 1 : 0) : (Number( "A" ) - OffValue) / span;
		Level = (float)Math.Clamp( level, 0, 1 );
	}

	protected override void OnUpdate() => Show();

	/// <summary>
	/// Puts the synced level on this machine's model.
	/// </summary>
	public void Show()
	{
		var tint = Current;
		if ( tint == shown ) return;

		var model = GameObject.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		if ( model is null ) return;

		shown = tint;
		model.Tint = tint;
	}
}
