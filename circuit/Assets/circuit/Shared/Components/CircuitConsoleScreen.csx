/// <summary>
/// Display: a scrolling console. Each time Write turns on, the Text input is added as a new line
/// at the bottom, and the oldest line scrolls off once there are more than its Lines setting.
/// Clear empties it. Write and Clear are also Sandbox signal inputs.
/// </summary>
[Title( "#circuit.component.console_screen" ), Icon( "terminal" )]
public sealed class CircuitConsoleScreen : CircuitScreen
{
	/// <summary>
	/// The longest line kept.
	/// </summary>
	public const int MaxLineLength = 80;

	readonly List<string> lines = new();
	int maxLines = 8;
	bool wasWrite;
	bool wasClear;

	/// <summary>
	/// How many lines it keeps (1–16).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.lines" ), Range( 1, 16 )]
	public int Lines
	{
		get => maxLines;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			var next = Math.Clamp( value, 1, 16 );
			if ( maxLines == next ) return;
			maxLines = next;
			if ( lines.Count > maxLines ) Refresh();
		}
	}

	/// <summary>
	/// The lines shown, oldest first.
	/// </summary>
	public IReadOnlyList<string> Written => lines;

	/// <summary>
	/// Adds a line when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Write { get => Bool( "Write" ); set => Receive( "Write", value ); }

	/// <summary>
	/// Empties the console when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Clear { get => Bool( "Clear" ); set => Receive( "Clear", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Text", CircuitType.String );
		ports.Input( "Write", CircuitType.Bool );
		ports.Input( "Clear", CircuitType.Bool );
		DefineScreenPorts( ports );
		ports.Setting( "Lines", CircuitType.Number );
	}

	protected override void Evaluate()
	{
		ReadScreenSettings();
		var write = Bool( "Write" );
		var clear = Bool( "Clear" );

		if ( clear && !wasClear ) lines.Clear();
		if ( write && !wasWrite ) Add( Text( "Text" ) );
		wasWrite = write;
		wasClear = clear;

		var keep = (int)Math.Clamp( SettingNumber( "Lines", Lines ), 1, 16 );
		while ( lines.Count > keep ) lines.RemoveAt( 0 );
		Show( Newest( string.Join( "\n", lines ) ) );
	}

	// A screen shows MaxShown characters. Drop whole lines from the top so the newest stay.
	static string Newest( string text )
	{
		if ( text.Length <= MaxShown ) return text;
		var start = text.IndexOf( '\n', text.Length - MaxShown - 1 );
		return text.Substring( start + 1 );
	}

	void Add( string text )
	{
		foreach ( var line in text.Split( '\n' ) )
			lines.Add( line.Length > MaxLineLength ? line.Substring( 0, MaxLineLength ) : line );
	}
}
