/// <summary>
/// A screen that shows text just off its face: the host decides the text (<see cref="Shown"/>),
/// every machine draws it each frame in the screen's colour and size (only within
/// <see cref="CircuitView.DrawDistance"/> of the camera, and never on a dedicated server).
/// The host sends a changed text at most ScreenUpdatesPerSecond times a second per screen and
/// within its owner's DisplayCharsPerPlayerPerSecond; changes in between are batched into the
/// next send, so a screen fed every tick doesn't re-send every tick.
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
		set => color = value;
	}

	/// <summary>
	/// The text's size (4–64).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.text_size" ), Range( 4, 64 )]
	public float TextSize
	{
		get => textSize;
		set => textSize = Clean( value, 4, 64, 16 );
	}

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
		if ( !(CircuitHost.Hooks().Display?.Invoke( this, pending.Length ) ?? true) ) return false;

		sentAt = now;
		Shown = pending;
		pending = null;
		Sends++;
		return true;
	}

	protected override void Think( float delta ) => Send( Time.NowDouble );

	protected override void OnUpdate()
	{
		if ( string.IsNullOrEmpty( Shown ) ) return;

		var face = WorldPosition + WorldRotation.Forward * (CircuitPlacement.HalfDepth( null ) + 0.5f);
		if ( !CircuitView.Near( face ) ) return;

		DebugOverlay.Text( face, Shown, TextSize, TextFlag.Center, Colour, 0, false );
	}
}
