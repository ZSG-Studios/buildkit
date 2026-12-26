/// <summary>
/// On controls the room light. Level or Color can drive the lens independently.
/// A wired Color, including black, overrides Level and the base colour.
/// </summary>
[Title( "#circuit.component.lamp" ), Icon( "lightbulb" )]
public sealed class CircuitLamp : CircuitComponent
{
	float offValue;
	float onValue = 1;
	Color offColor = new Color( 0.9f, 0.2f, 0.15f );
	Color onColor = new Color( 0.2f, 0.9f, 0.3f );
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
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; offColor = value; Refresh(); }
	}

	/// <summary>
	/// The colour at the on value.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.on_color" )]
	public Color OnColor
	{
		get => onColor;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; onColor = value; Refresh(); }
	}

	bool ownCastLight = true;
	[Property, ClientEditable, Title( "#circuit.setting.cast_light" )]
	public bool CastLight { get => ownCastLight; set { if ( MayEditSettings( Rpc.Caller ) ) ownCastLight = value; } }

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();

	// Wired settings, as every machine draws them: 0 while the setting itself counts. CastLight: 1 off, 2 on.
	[Sync( SyncFlags.FromHost )] public float WiredRadius { get; set; }
	[Sync( SyncFlags.FromHost )] public float WiredBrightness { get; set; }
	[Sync( SyncFlags.FromHost )] public int WiredCast { get; set; }

	[Sync( SyncFlags.FromHost )] public bool IndicatorActive { get; set; }
	bool pendingIndicator;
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
	/// Its colour with no gradient or RGB cable.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.color" )]
	public Color Colour
	{
		get => color;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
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
		set { if ( MayEditSettings( Rpc.Caller ) ) radius = Clean( value, 16, 1024, 256 ); }
	}

	/// <summary>
	/// How bright the light is (0.1–10).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.brightness" ), Range( 0.1f, 10 )]
	public float Brightness
	{
		get => brightness;
		set { if ( MayEditSettings( Rpc.Caller ) ) brightness = Clean( value, 0.1f, 10, 1 ); }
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

	bool nativeLevel;
	ManualLink levelLink;
	Component levelSource;
	string levelOutput;
	float nativeReading;
	int levelCursor;

	[SignalInput]
	public float Level
	{
		get => (float)Number( "Level" );
		set
		{
			if ( !Networking.IsHost ) return;
			// Hydraulic position and motor angle can stay silent after a change.
			// Keep that delivery only for the live carrier, even when masked.
			if ( !CurrentLevelLink() ) FindLevelLink( true );
			if ( levelLink is not null ) nativeReading = value;
			bool first = !nativeLevel;
			if ( IsWired( "Level" ) )
			{
				if ( levelLink is not null ) nativeLevel = true;
				return;
			}
			nativeLevel = true;
			var same = Level == value;
			Receive( "Level", value );
			if ( first && same ) Refresh();
		}
	}

	bool LevelStamp( ManualLink link )
	{
		return link.IsValid() && !link.GameObject.IsDestroyed && link.GameObject.Parent == GameObject &&
			link.SignalTarget == this && link.SignalSource.IsValid() && !link.SignalSource.GameObject.IsDestroyed &&
			string.Equals( link.SignalInputId, "Level", StringComparison.OrdinalIgnoreCase );
	}

	bool CurrentLevelLink()
	{
		return LevelStamp( levelLink ) && levelLink.SignalSource == levelSource && levelLink.SignalOutputId == levelOutput;
	}

	void ForgetLevelLink()
	{
		levelLink = null;
		levelSource = null;
		levelOutput = null;
		nativeReading = 0;
	}

	void FindLevelLink( bool delivery = false )
	{
		if ( levelLink is not null ) ForgetLevelLink();
		var children = GameObject.Children;
		if ( children.Count == 0 )
		{
			levelCursor = 0;
			return;
		}
		// A one-off delivery must bind now or be discarded. Its carrier can
		// precede the sweep cursor or lie beyond this sweep's eight children.
		if ( delivery || levelCursor >= children.Count ) levelCursor = 0;
		var stop = delivery ? children.Count : Math.Min( children.Count, levelCursor + 8 );
		while ( levelCursor < stop )
		{
			var child = children[levelCursor];
			levelCursor++;
			if ( !child.IsValid() || child.IsDestroyed ) continue;
			var link = child.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			if ( !LevelStamp( link ) ) continue;
			levelLink = link;
			levelSource = link.SignalSource;
			levelOutput = link.SignalOutputId;
			levelCursor = 0;
			return;
		}
		if ( levelCursor >= children.Count ) levelCursor = 0;
	}

	// Select can connect a steady zero without a delivery, or lose a source
	// without a release. Inspect only direct stock carriers in the host sweep.
	public bool CheckLevelLink()
	{
		if ( !Networking.IsHost || CurrentLevelLink() ) return false;
		var lost = levelLink is not null;
		FindLevelLink();
		var changed = lost && !IsWired( "Level" ) && Accept( "Level", CircuitValue.Of( 0.0 ) );
		if ( levelCursor != 0 ) return changed;
		var connected = levelLink is not null;
		if ( connected == nativeLevel ) return changed;
		nativeLevel = connected;
		if ( !connected && !lost && !IsWired( "Level" ) ) Accept( "Level", CircuitValue.Of( 0.0 ) );
		return true;
	}

	// Called only when the named input is removed. Never replay a stock event.
	public bool ResetLevel()
	{
		if ( !Networking.IsHost || IsWired( "Level" ) ) return false;
		if ( !CurrentLevelLink() ) FindLevelLink();
		nativeLevel = levelLink is not null;
		return Accept( "Level", CircuitValue.Of( (double)nativeReading ) ) || !nativeLevel;
	}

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
		ports.Input( "Level", CircuitType.Number );
		ports.Input( "Color", CircuitType.Vector );
		ports.Setting( "Brightness", CircuitType.Number );
		ports.Setting( "Radius", CircuitType.Number );
		ports.Setting( "CastLight", CircuitType.Bool );
		ports.Setting( "OffColor", CircuitType.Vector );
		ports.Setting( "OnColor", CircuitType.Vector );
		ports.Setting( "OffValue", CircuitType.Number );
		ports.Setting( "OnValue", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
	}

	protected override void Evaluate()
	{
		var rgb = Vector( "Color" );
		var level = nativeLevel || IsWired( "Level" );
		var colored = IsWired( "Color" ) || !rgb.IsNearZeroLength;
		var on = (double)SettingNumber( "OnValue", OnValue );
		var off = (double)SettingNumber( "OffValue", OffValue );
		var span = on - off;
		var reading = Number( "Level" );
		var amount = span == 0 ? (reading >= on ? 1 : 0) : (reading - off) / span;
		var low = IsWired( "OffColor" ) ? CircuitScreen.Rgb( Vector( "OffColor" ) ) : OffColor;
		var high = IsWired( "OnColor" ) ? CircuitScreen.Rgb( Vector( "OnColor" ) ) : OnColor;
		var tint = level ? Color.Lerp( low, high, (float)Math.Clamp( amount, 0, 1 ) ) : Colour;
		WiredRadius = IsWired( "Radius" ) ? (float)Math.Clamp( Number( "Radius" ), 16, 1024 ) : 0;
		WiredBrightness = IsWired( "Brightness" ) ? (float)Math.Clamp( Number( "Brightness" ), 0.1, 10 ) : 0;
		WiredCast = IsWired( "CastLight" ) ? (Bool( "CastLight" ) ? 2 : 1) : 0;
		pendingIndicator = level || IsWired( "Color" );
		if ( colored ) tint = new Color( Math.Clamp( rgb.x, 0, 255 ) / 255, Math.Clamp( rgb.y, 0, 255 ) / 255, Math.Clamp( rgb.z, 0, 255 ) / 255 );
		var lit = power.Read( Bool( "On" ), ToggleOn );
		Set( "Active", lit );
		Offer( lit, Quantise( tint ) );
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
		waiting = pendingIndicator != IndicatorActive || lit != Lit || tint != Tint;
		pendingLit = lit;
		pendingTint = tint;
		if ( !Send( Time.NowDouble ) && waiting ) CircuitHost.Hooks().Thinking( this, true );
	}

	/// <summary>
	/// Sends the waiting look if the lamp is under IndicatorUpdatesPerSecond at <paramref name="now"/>
	/// and its owner under the display allowance. Host only. Returns whether it sent.
	/// </summary>
	public bool Send( double now )
	{
		if ( !waiting || !Networking.IsHost ) return false;
		if ( !sends.Take( now, CircuitHost.Limits().IndicatorUpdatesPerSecond ) ) return false;
		if ( !CircuitHost.Hooks().Display( this, 4 ) ) return false;

		IndicatorActive = pendingIndicator;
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
		if ( !waiting ) CircuitHost.Hooks().Thinking( this, false );
	}

	protected override void OnUpdate() => Show();

	/// <summary>
	/// Puts the synced state on this machine's light and model.
	/// </summary>
	public void Show()
	{
		if ( !light.IsValid() ) light = GameObject.Components.Get<PointLight>( FindMode.EverythingInSelf );
		if ( light is null ) return;

		var cast = Lit && (WiredCast == 0 ? CastLight : WiredCast == 2);
		if ( light.Enabled != cast ) light.Enabled = cast;
		var reach = WiredRadius > 0 ? WiredRadius : Radius;

		// Only touch the light when something changed: setting it marks the scene light dirty.
		var glow = Tint * (WiredBrightness > 0 ? WiredBrightness : Brightness);
		if ( Lit && (shownRadius != reach || shownGlow != glow) )
		{
			shownRadius = reach;
			shownGlow = glow;
			light.Radius = reach;
			light.LightColor = glow;
		}

		var lens = Lit || IndicatorActive;
		if ( shown == lens && shownTint == Tint && model.IsValid() ) return;

		shown = lens;
		shownTint = Tint;
		if ( !model.IsValid() ) model = GameObject.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		if ( model is not null ) model.Tint = lens ? Tint : BulbTint();
	}

	/// <summary>
	/// The unlit bulb's colour: this lamp's look (the warm bulb), or white for a lamp without one.
	/// </summary>
	public Color BulbTint() => CircuitField.Uses( GameObject, "lamp" )
		? new Color( 0.16f, 0.19f, 0.2f ) : CircuitLooks.Find( CatalogId )?.Tint ?? Color.White;

	protected override void OnDisabled()
	{
		if ( light.IsValid() ) light.Enabled = false;
		if ( model.IsValid() && !GameObject.IsDestroyed ) model.Tint = BulbTint();
		model = null;
		ForgetLevelLink();
		levelCursor = 0;
		base.OnDisabled();
	}
}
