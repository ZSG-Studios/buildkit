/// <summary>
/// A screen that shows text just off its face: the host decides the text (<see cref="Shown"/>),
/// every machine draws it each frame in the screen's colour and size.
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
	/// Shows <paramref name="text"/>, cut to <see cref="MaxShown"/> characters. Host only.
	/// </summary>
	protected void Show( string text )
	{
		text ??= "";
		if ( text.Length > MaxShown ) text = text.Substring( 0, MaxShown );
		if ( Shown != text ) Shown = text;
	}

	protected override void OnUpdate()
	{
		if ( string.IsNullOrEmpty( Shown ) ) return;

		var face = WorldPosition + WorldRotation.Forward * (CircuitPlacement.HalfDepth( null ) + 0.5f);
		DebugOverlay.Text( face, Shown, TextSize, TextFlag.Center, Colour, 0, false );
	}
}
