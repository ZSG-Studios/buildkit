/// <summary>
/// Display: a square grid of coloured pixels in front of its face. Each time Draw turns on, the
/// pixel at X, Y (from 0, top left) takes the Color input (red, green, blue 0–255); Clear turns
/// every pixel black. Draw and Clear are also Sandbox signal inputs. The host sends the picture
/// (four base64 characters a pixel) at most ScreenUpdatesPerSecond times a second, within its
/// owner's DisplayCharsPerPlayerPerSecond, so many draws in a tick cost one send; clients draw it
/// only near the camera (<see cref="CircuitView"/>).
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
	bool dirty;
	double sentAt = double.NegativeInfinity;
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
			Changed();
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
	/// Every pixel as three bytes (red, green, blue) in base64, row by row (see <see cref="Encode"/>).
	/// Set by the host at most ScreenUpdatesPerSecond times a second.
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
	/// How many times the host sent a new picture. Host only, for tests and diagnostics.
	/// </summary>
	public int Sends { get; set; }

	public override bool Thinks => true;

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
		if ( changed ) Changed();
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

	/// <summary>
	/// <paramref name="pixels"/> (0xRRGGBB each) as base64 of three bytes per pixel: four characters
	/// for each pixel, 4096 for a full 32x32 screen.
	/// </summary>
	public static string Encode( int[] pixels )
	{
		var bytes = new byte[pixels.Length * 3];
		for ( var i = 0; i < pixels.Length; i++ )
		{
			var pixel = pixels[i];
			bytes[i * 3] = (byte)((pixel >> 16) & 255);
			bytes[i * 3 + 1] = (byte)((pixel >> 8) & 255);
			bytes[i * 3 + 2] = (byte)(pixel & 255);
		}

		return Convert.ToBase64String( bytes );
	}

	/// <summary>
	/// The pixels in a picture made by <see cref="Encode"/> (none for a broken one, which only a
	/// bad host could send).
	/// </summary>
	public static int[] Decode( string picture )
	{
		if ( string.IsNullOrEmpty( picture ) ) return System.Array.Empty<int>();

		byte[] bytes;
		try
		{
			bytes = Convert.FromBase64String( picture );
		}
		catch ( FormatException )
		{
			return System.Array.Empty<int>();
		}

		var count = Math.Min( bytes.Length / 3, MaxResolution * MaxResolution );
		var pixels = new int[count];
		for ( var i = 0; i < count; i++ ) pixels[i] = (bytes[i * 3] << 16) | (bytes[i * 3 + 1] << 8) | bytes[i * 3 + 2];
		return pixels;
	}

	/// <summary>
	/// Sends the picture at <paramref name="now"/> if it changed and the screen's rate and its
	/// owner's allowance allow. Returns whether it was sent. Host only.
	/// </summary>
	public bool Send( double now )
	{
		if ( !dirty || !Networking.IsHost ) return false;
		if ( !RateDue( sentAt, now, CircuitHost.Limits().ScreenUpdatesPerSecond ) ) return false;

		var picture = Encode( pixels );
		if ( !(CircuitHost.Hooks().Display?.Invoke( this, picture.Length ) ?? true) ) return false;

		sentAt = now;
		dirty = false;
		if ( Picture != picture ) Picture = picture;
		Sends++;
		return true;
	}

	protected override void Think( float delta ) => Send( Time.NowDouble );

	void Changed()
	{
		dirty = true;
		Send( Time.NowDouble );
	}

	protected override void OnUpdate()
	{
		if ( decodedFrom != Picture )
		{
			decodedFrom = Picture;
			decoded = Decode( Picture );
		}

		if ( decoded.Length == 0 || !CircuitView.Near( WorldPosition ) ) return;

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
}
