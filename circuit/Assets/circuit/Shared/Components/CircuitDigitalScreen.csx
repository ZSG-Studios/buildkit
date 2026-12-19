/// <summary>
/// Display: a square grid of coloured pixels in front of its face. Each time Draw turns on, the
/// pixel at X, Y (from 0, top left) takes the Color input (red, green, blue 0–255); Clear turns
/// every pixel black. Draw and Clear are also Sandbox signal inputs.
/// </summary>
[Title( "#circuit.component.digital_screen" ), Icon( "grid_on" )]
public sealed class CircuitDigitalScreen : CircuitComponent
{
	/// <summary>
	/// The most pixels per side.
	/// </summary>
	public const int MaxResolution = 32;

	int resolution = 16;
	float width = 48;
	int[] pixels = new int[16 * 16];
	bool wasDraw;
	bool wasClear;
	string decodedFrom;
	int[] decoded = System.Array.Empty<int>();

	/// <summary>
	/// Pixels per side (1–32). Changing it clears the screen.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.resolution" ), Range( 1, 32 )]
	public int Resolution
	{
		get => resolution;
		set
		{
			var clamped = Math.Clamp( value, 1, MaxResolution );
			if ( clamped == resolution ) return;

			resolution = clamped;
			pixels = new int[resolution * resolution];
			Publish();
		}
	}

	/// <summary>
	/// How wide the picture is, in units (8–256).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.width" ), Range( 8, 256 )]
	public float Width
	{
		get => width;
		set => width = Clean( value, 8, 256, 48 );
	}

	/// <summary>
	/// Every pixel as six hex digits (RRGGBB), row by row. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string Picture { get; set; } = "";

	/// <summary>
	/// Draws the pixel at X, Y when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Draw { get => Bool( "Draw" ); set => Receive( "Draw", value ); }

	/// <summary>
	/// Turns every pixel black when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Clear { get => Bool( "Clear" ); set => Receive( "Clear", value ); }

	/// <summary>
	/// The pixel at <paramref name="x"/>, <paramref name="y"/> as 0xRRGGBB, or -1 off the screen.
	/// </summary>
	public int Pixel( int x, int y )
	{
		if ( x < 0 || y < 0 || x >= resolution || y >= resolution ) return -1;

		return pixels[y * resolution + x];
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "X", CircuitType.Number );
		ports.Input( "Y", CircuitType.Number );
		ports.Input( "Color", CircuitType.Vector );
		ports.Input( "Draw", CircuitType.Bool );
		ports.Input( "Clear", CircuitType.Bool );
	}

	protected override void Evaluate()
	{
		var draw = Bool( "Draw" );
		var clear = Bool( "Clear" );
		var changed = false;

		if ( clear && !wasClear )
		{
			System.Array.Clear( pixels, 0, pixels.Length );
			changed = true;
		}

		if ( draw && !wasDraw )
		{
			var x = (int)Math.Floor( Number( "X" ) );
			var y = (int)Math.Floor( Number( "Y" ) );
			if ( x >= 0 && y >= 0 && x < resolution && y < resolution )
			{
				pixels[y * resolution + x] = Pack( Vector( "Color" ) );
				changed = true;
			}
		}

		wasDraw = draw;
		wasClear = clear;
		if ( changed ) Publish();
	}

	/// <summary>
	/// An RGB vector (0–255 each) as 0xRRGGBB.
	/// </summary>
	public static int Pack( Vector3 rgb )
	{
		var r = (int)Math.Clamp( rgb.x, 0, 255 );
		var g = (int)Math.Clamp( rgb.y, 0, 255 );
		var b = (int)Math.Clamp( rgb.z, 0, 255 );
		return (r << 16) | (g << 8) | b;
	}

	void Publish()
	{
		if ( !Networking.IsHost ) return;

		var text = new System.Text.StringBuilder( pixels.Length * 6 );
		foreach ( var pixel in pixels ) text.Append( pixel.ToString( "x6" ) );
		Picture = text.ToString();
	}

	protected override void OnUpdate()
	{
		if ( decodedFrom != Picture ) Decode();
		if ( decoded.Length == 0 ) return;

		var side = (int)Math.Round( Math.Sqrt( decoded.Length ) );
		var plane = Model.Plane;
		if ( side <= 0 || plane is null ) return;

		var facing = Rotation.LookAt( WorldRotation.Forward, WorldRotation.Up );
		var pixel = Width / side;
		var scale = pixel / Math.Max( 1, plane.Bounds.Size.x );
		var corner = WorldPosition + WorldRotation.Forward * (CircuitPlacement.HalfDepth( null ) + 0.5f)
			- facing.Right * (Width * 0.5f - pixel * 0.5f) + facing.Up * (Width * 0.5f - pixel * 0.5f);
		var turn = facing * Rotation.FromPitch( 90 );

		for ( var i = 0; i < decoded.Length; i++ )
		{
			var rgb = decoded[i];
			if ( rgb == 0 ) continue;

			var position = corner + facing.Right * (pixel * (i % side)) - facing.Up * (pixel * (i / side));
			var color = new Color( ((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f );
			DebugOverlay.Model( plane, color: color, transform: new Transform( position, turn, scale ), castShadows: false );
		}
	}

	void Decode()
	{
		decodedFrom = Picture;
		var text = Picture ?? "";
		var count = text.Length / 6;
		decoded = new int[count];
		for ( var i = 0; i < count; i++ )
		{
			if ( !int.TryParse( text.Substring( i * 6, 6 ), System.Globalization.NumberStyles.HexNumber, null, out decoded[i] ) ) decoded[i] = 0;
		}
	}
}
