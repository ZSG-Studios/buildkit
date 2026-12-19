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
		Lit = Bool( "On" );
		Tint = rgb.IsNearZeroLength ? Colour : new Color( Math.Clamp( rgb.x, 0, 255 ) / 255, Math.Clamp( rgb.y, 0, 255 ) / 255, Math.Clamp( rgb.z, 0, 255 ) / 255 );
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
		if ( model is not null ) model.Tint = Lit ? Tint : Color.White;
	}
}
