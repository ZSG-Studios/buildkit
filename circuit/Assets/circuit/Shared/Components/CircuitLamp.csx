/// <summary>
/// Display: a light that shines while On is on. Its colour is the Color input (red, green, blue
/// 0–255), or its Colour setting while that input is black. On is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.component.lamp" ), Icon( "lightbulb" )]
public sealed class CircuitLamp : CircuitComponent
{
	Color color = new Color( 1, 0.9f, 0.7f );
	float radius = 256;
	float brightness = 1;
	bool shown;
	Color shownTint;
	float shownRadius = -1;
	Color shownGlow;
	PointLight light;
	ModelRenderer model;
	bool waiting;
	bool pendingLit;
	Color pendingTint;
	readonly CircuitSendBucket sends = new();

	/// <summary>
	/// Its colour while the Color input is black.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.color" )]
	public Color Colour
	{
		get => color;
		set
		{
			color = value;
			Refresh();
		}
	}

	/// <summary>
	/// How far the light reaches (16–1024 units).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.radius" ), Range( 16, 1024 )]
	public float Radius
	{
		get => radius;
		set => radius = Clean( value, 16, 1024, 256 );
	}

	/// <summary>
	/// How bright the light is (0.1–10).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.brightness" ), Range( 0.1f, 10 )]
	public float Brightness
	{
		get => brightness;
		set => brightness = Clean( value, 0.1f, 10, 1 );
	}

	/// <summary>
	/// Whether it's lit. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public bool Lit { get; set; }

	/// <summary>
	/// The light's colour now. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public Color Tint { get; set; } = Color.White;

	/// <summary>
	/// Lights it while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool On { get => Bool( "On" ); set => Receive( "On", value ); }

	/// <summary>
	/// Adds a lamp, and the light it drives, to a new object.
	/// </summary>
	public static CircuitLamp Build( GameObject go )
	{
		var light = go.AddComponent<PointLight>();
		light.Enabled = false;
		return go.AddComponent<CircuitLamp>();
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "Color", CircuitType.Vector );
	}

	protected override void Evaluate()
	{
		var rgb = Vector( "Color" );
		var tint = rgb.IsNearZeroLength ? Colour : new Color( Math.Clamp( rgb.x, 0, 255 ) / 255, Math.Clamp( rgb.y, 0, 255 ) / 255, Math.Clamp( rgb.z, 0, 255 ) / 255 );
		Offer( Bool( "On" ), Quantise( tint ) );
	}

	/// <summary>
	/// How many times the host has sent a new look (lit, colour) to clients.
	/// </summary>
	public int Sends { get; set; }

	/// <summary>
	/// Whether it will be lit once the send rate allows (<see cref="Lit"/> when nothing waits).
	/// </summary>
	public bool ShowingLit => waiting ? pendingLit : Lit;

	/// <summary>
	/// The colour it will show once the send rate allows (<see cref="Tint"/> when nothing waits).
	/// </summary>
	public Color ShowingTint => waiting ? pendingTint : Tint;

	/// <summary>
	/// A colour rounded to 8-bit channels, so tiny changes send nothing.
	/// </summary>
	public static Color Quantise( Color color )
	{
		return new Color( Step( color.r ), Step( color.g ), Step( color.b ), Step( color.a ) );
	}

	static float Step( float channel ) => float.IsFinite( channel ) ? MathF.Round( Math.Clamp( channel, 0, 1 ) * 255 ) / 255 : 0;

	public override bool Thinks => true;

	void Offer( bool lit, Color tint )
	{
		waiting = lit != Lit || tint != Tint;
		pendingLit = lit;
		pendingTint = tint;
		if ( !Send( Time.NowDouble ) && waiting ) CircuitHost.Hooks().Thinking?.Invoke( this, true );
	}

	/// <summary>
	/// Sends the waiting look if the lamp is under IndicatorUpdatesPerSecond at <paramref name="now"/>
	/// and its owner under the display allowance. Host only. Returns whether it sent.
	/// </summary>
	public bool Send( double now )
	{
		if ( !waiting || !Networking.IsHost ) return false;
		if ( !sends.Take( now, CircuitHost.Limits().IndicatorUpdatesPerSecond ) ) return false;
		if ( !(CircuitHost.Hooks().Display?.Invoke( this, 4 ) ?? true) ) return false;

		if ( Lit != pendingLit ) Lit = pendingLit;
		if ( Tint != pendingTint ) Tint = pendingTint;
		waiting = false;
		Sends++;
		return true;
	}

	// Thinks only while a look waits for the send rate, then sleeps.
	protected override void Think( float delta )
	{
		Send( Time.NowDouble );
		if ( !waiting ) CircuitHost.Hooks().Thinking?.Invoke( this, false );
	}

	protected override void OnUpdate() => Show();

	/// <summary>
	/// Puts the synced state on this machine's light and model.
	/// </summary>
	public void Show()
	{
		if ( !light.IsValid() ) light = GameObject.Components.Get<PointLight>( FindMode.EverythingInSelf );
		if ( light is null ) return;

		if ( light.Enabled != Lit ) light.Enabled = Lit;

		// Only touch the light when something changed: setting it marks the scene light dirty.
		var glow = Tint * Brightness;
		if ( Lit && (shownRadius != Radius || shownGlow != glow) )
		{
			shownRadius = Radius;
			shownGlow = glow;
			light.Radius = Radius;
			light.LightColor = glow;
		}

		if ( shown == Lit && shownTint == Tint ) return;

		shown = Lit;
		shownTint = Tint;
		if ( !model.IsValid() ) model = GameObject.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		if ( model is not null ) model.Tint = Lit ? Tint : BulbTint();
	}

	/// <summary>
	/// The unlit bulb's colour: this lamp's look (the warm bulb), or white for a lamp without one.
	/// </summary>
	public Color BulbTint() => CircuitLooks.Find( CatalogId )?.Tint ?? Color.White;
}
