/// <summary>
/// A screen that shows text on its face: the host decides the text (<see cref="Shown"/>) and the
/// client panel pool (<c>CircuitLookPanels</c>) draws it, white on this machine's part by default,
/// near the camera only. The host sends a changed text at most ScreenUpdatesPerSecond times a
/// second per screen and within its owner's DisplayCharsPerPlayerPerSecond; changes in between
/// are batched into the next send, so a screen fed every tick doesn't re-send every tick.
/// </summary>
[Hide]
public class CircuitScreen : CircuitComponent
{
	/// <summary>
	/// The longest text a screen shows.
	/// </summary>
	public const int MaxShown = 1024;

	Color color = Color.White;
	float textSize = 16;
	string pending;
	double sentAt = double.NegativeInfinity;

	/// <summary>
	/// The text's colour.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.color" )]
	public Color Colour
	{
		get => color;
		set { if ( MayEditSettings( Rpc.Caller ) ) color = value; }
	}

	/// <summary>
	/// The text's size (4–64).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.text_size" ), Range( 4, 64 )]
	public float TextSize
	{
		get => textSize;
		set { if ( MayEditSettings( Rpc.Caller ) ) textSize = Clean( value, 4, 64, 16 ); }
	}

	/// <summary>Whether On is wired and off: the face is blank. Set by the host.</summary>
	[Sync( SyncFlags.FromHost )]
	public bool Dark { get; set; }

	/// <summary>The wired Color; see-through while none is wired. Set by the host.</summary>
	[Sync( SyncFlags.FromHost )]
	public Color WiredColour { get; set; }

	/// <summary>The wired TextSize; 0 while none is wired. Set by the host.</summary>
	[Sync( SyncFlags.FromHost )]
	public float WiredSize { get; set; }

	/// <summary>The colour the face is drawn in.</summary>
	public Color Ink => WiredColour.a > 0 ? WiredColour : Colour;

	/// <summary>The text size the face is drawn at.</summary>
	public float InkSize => WiredSize > 0 ? WiredSize : TextSize;

	/// <summary>The inputs and output every screen has. Declared after a screen's own, so theirs keep their places.</summary>
	protected static void DefineScreenPorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "Color", CircuitType.Vector );
		ports.Setting( "TextSize", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
	}

	/// <summary>Takes the wired screen settings. Each screen's Evaluate calls it. Host only.</summary>
	protected void ReadScreenSettings()
	{
		Dark = !SettingBool( "On", true );
		WiredColour = IsWired( "Color" ) ? Rgb( Vector( "Color" ) ) : default;
		WiredSize = IsWired( "TextSize" ) ? (float)Math.Clamp( Number( "TextSize" ), 4, 64 ) : 0;
		Set( "Active", !Dark );
	}

	/// <summary>A wired colour, red, green and blue 0 to 255.</summary>
	public static Color Rgb( Vector3 rgb ) =>
		new Color( Math.Clamp( rgb.x, 0, 255 ) / 255, Math.Clamp( rgb.y, 0, 255 ) / 255, Math.Clamp( rgb.z, 0, 255 ) / 255 );

	/// <summary>
	/// What the screen shows. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string Shown { get; set; } = "";

	/// <summary>
	/// The text the host will send next (what <see cref="Shown"/> becomes), or <see cref="Shown"/>
	/// when nothing is waiting. Host only.
	/// </summary>
	public string Showing => pending ?? Shown;

	/// <summary>
	/// How many times the host sent a new text. Host only, for tests and diagnostics.
	/// </summary>
	public int Sends { get; set; }

	public override bool Thinks => true;

	/// <summary>
	/// Shows <paramref name="text"/>, cut to <see cref="MaxShown"/> characters: sends it now if the
	/// screen's rate and its owner's allowance allow, else with a later tick. Host only.
	/// </summary>
	protected void Show( string text )
	{
		text ??= "";
		if ( text.Length > MaxShown ) text = text.Substring( 0, MaxShown );
		if ( text == Showing ) return;

		pending = text == Shown ? null : text;
		Send( Time.NowDouble );
	}

	/// <summary>
	/// Sends the waiting text at <paramref name="now"/> if the screen's rate and its owner's
	/// allowance allow. Returns whether it was sent. Host only.
	/// </summary>
	public bool Send( double now )
	{
		if ( pending is null || !Networking.IsHost ) return false;
		if ( !RateDue( sentAt, now, CircuitHost.Limits().ScreenUpdatesPerSecond ) ) return false;
		if ( !CircuitHost.Hooks().Display( this, pending.Length ) ) return false;

		sentAt = now;
		Shown = pending;
		pending = null;
		Sends++;
		return true;
	}

	protected override void Think( float delta ) => Send( Time.NowDouble );
}
