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
	float pending = -1;
	readonly CircuitSendBucket sends = new();

	/// <summary>
	/// The value shown fully in the "off" colour.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => offValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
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
		set { if ( MayEditSettings( Rpc.Caller ) ) offColor = value; }
	}

	/// <summary>
	/// The colour at the on value.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.on_color" )]
	public Color OnColor
	{
		get => onColor;
		set { if ( MayEditSettings( Rpc.Caller ) ) onColor = value; }
	}

	/// <summary>The wired OffColor and OnColor; see-through while none is wired. Set by the host.</summary>
	[Sync( SyncFlags.FromHost )] public Color WiredOff { get; set; }
	[Sync( SyncFlags.FromHost )] public Color WiredOn { get; set; }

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
	public Color Current => Color.Lerp( WiredOff.a > 0 ? WiredOff : OffColor, WiredOn.a > 0 ? WiredOn : OnColor, Level );

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Number );
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "OffColor", CircuitType.Vector );
		ports.Setting( "OnColor", CircuitType.Vector );
		ports.Setting( "OffValue", CircuitType.Number );
		ports.Setting( "OnValue", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
	}

	protected override void Evaluate()
	{
		var high = (double)SettingNumber( "OnValue", OnValue );
		var low = (double)SettingNumber( "OffValue", OffValue );
		var span = high - low;
		var level = span == 0 ? (Number( "A" ) >= high ? 1 : 0) : (Number( "A" ) - low) / span;
		// Switched off it shows the off colour, whatever A says.
		if ( !SettingBool( "On", true ) ) level = 0;
		WiredOff = IsWired( "OffColor" ) ? CircuitScreen.Rgb( Vector( "OffColor" ) ) : default;
		WiredOn = IsWired( "OnColor" ) ? CircuitScreen.Rgb( Vector( "OnColor" ) ) : default;
		Set( "Active", level > 0 );
		Offer( Quantise( (float)Math.Clamp( level, 0, 1 ) ) );
	}

	/// <summary>
	/// How many times the host has sent a new level to clients.
	/// </summary>
	public int Sends { get; set; }

	/// <summary>
	/// The level that will be shown once the send rate allows, or <see cref="Level"/> when none waits.
	/// </summary>
	public float Showing => pending >= 0 ? pending : Level;

	/// <summary>
	/// A level rounded to 1/255, the steps a colour can show, so tiny changes send nothing.
	/// </summary>
	public static float Quantise( float level ) => float.IsFinite( level ) ? MathF.Round( Math.Clamp( level, 0, 1 ) * 255 ) / 255 : 0;

	public override bool Thinks => true;

	void Offer( float level )
	{
		pending = level == Level ? -1 : level;
		if ( !Send( Time.NowDouble ) && pending >= 0 ) CircuitHost.Hooks().Thinking( this, true );
	}

	/// <summary>
	/// Sends the waiting level if the indicator is under IndicatorUpdatesPerSecond at
	/// <paramref name="now"/> and its owner under the display allowance. Host only. Returns whether it sent.
	/// </summary>
	public bool Send( double now )
	{
		if ( pending < 0 || !Networking.IsHost ) return false;
		if ( !sends.Take( now, CircuitHost.Limits().IndicatorUpdatesPerSecond ) ) return false;
		if ( !CircuitHost.Hooks().Display( this, 4 ) ) return false;

		Level = pending;
		pending = -1;
		Sends++;
		return true;
	}

	// Thinks only while a level waits for the send rate, then sleeps.
	protected override void Think( float delta )
	{
		Send( Time.NowDouble );
		if ( pending < 0 ) CircuitHost.Hooks().Thinking( this, false );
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
