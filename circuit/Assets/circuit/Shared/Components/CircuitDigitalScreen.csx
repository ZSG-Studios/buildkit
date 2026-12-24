/// <summary>
/// Display: a square grid of coloured pixels on a black face just off its body. Each time
/// Draw turns on, the pixel at X, Y (from 0, top left) takes the Color input (red, green, blue
/// 0–255); Clear turns every pixel black. Draw and Clear are also Sandbox signal inputs. The host
/// sends the picture (four base64 characters a pixel) at most ScreenUpdatesPerSecond times a
/// second, within its owner's DisplayCharsPerPlayerPerSecond, so many draws in a tick cost one
/// send; clients draw it only near the camera (<see cref="CircuitView"/>).
/// </summary>
[Title( "#circuit.component.digital_screen" ), Icon( "grid_on" )]
public sealed class CircuitDigitalScreen : CircuitComponent
{
	/// <summary>
	/// The most pixels per side.
	/// </summary>
	public const int MaxResolution = 32;

	// Model.Plane carries a development texture. Override it with uniform white
	// so the model tint supplies the entire colour of each cell and the backing.
	Material solid;
	bool triedSolid;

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
		if ( !Networking.IsHost ) return PublishedPixel( x, y );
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
		if ( picture == Picture )
		{
			dirty = false;
			return false;
		}
		if ( !CircuitHost.Hooks().Display( this, picture.Length ) ) return false;

		sentAt = now;
		dirty = false;
		Picture = picture;
		Sends++;
		return true;
	}

	protected override void Think( float delta ) => Send( Time.NowDouble );

	void Changed()
	{
		dirty = true;
		Send( Time.NowDouble );
	}

	/// <summary>
	/// Read the host snapshot using its own row stride, even if the settings arrive later.
	/// </summary>
	public int PublishedPixel( int x, int y )
	{
		var side = FrameSide();
		if ( x < 0 || y < 0 || x >= side || y >= side ) return -1;
		return decoded.Length == 0 ? 0 : decoded[y * side + x];
	}

	int FrameSide()
	{
		if ( decodedFrom != Picture )
		{
			decodedFrom = Picture;
			decoded = Decode( Picture );
		}

		if ( string.IsNullOrEmpty( Picture ) ) return resolution;
		var side = (int)Math.Round( Math.Sqrt( decoded.Length ) );
		return side * side == decoded.Length ? side : 0;
	}

	/// <summary>The backing plane sits a quarter unit beyond the front of the body.</summary>
	public static Transform FacePlane( Transform body, float depth, float width, Model plane )
	{
		var centre = body.Position + body.Rotation.Forward * (depth + 0.25f);
		return new Transform( centre, body.Rotation * Rotation.FromPitch( 90 ), width / Math.Max( 1, plane.Bounds.Size.x ) );
	}

	/// <summary>Transform the housing's front once. A zero scale means there is no drawable face.</summary>
	public static Transform Backing( Transform body, Model housing, float width, Model plane )
	{
		var invalid = new Transform( Vector3.Zero, Rotation.Identity, Vector3.Zero );
		if ( housing is null || housing.IsError || !CircuitDistrict.Matches( housing, CircuitField.Root + "monitor.vmdl" ) ||
			plane is null || plane.IsError ||
			!CircuitPlacement.IsFinite( body.Position ) || !CircuitPlacement.IsFinite( body.Rotation ) ||
			!CircuitPlacement.IsFinite( body.Scale ) || body.Scale.x <= 0 || body.Scale.y <= 0 || body.Scale.z <= 0 ||
			!float.IsFinite( width ) || width < 8f || width > 256f ) return invalid;

		var bounds = housing.Bounds;
		var size = bounds.Size;
		var span = plane.Bounds.Size.x;
		if ( !CircuitPlacement.IsFinite( size ) || size.x <= 0 || size.y <= 0 || size.z <= 0 ||
			!float.IsFinite( span ) || span <= 0 ) return invalid;
		var front = body.PointToWorld( bounds.Center + Vector3.Forward * (size.x * 0.5f) + Vector3.Up * CircuitTvSize.GlassUp );
		// Fit the square to the glass before applying the housing scale.
		var extent = Math.Min( width, size.z - CircuitTvSize.GlassTrim ) * body.Scale.y;
		if ( !CircuitPlacement.IsFinite( front ) || !float.IsFinite( extent ) || extent <= 0 ) return invalid;
		var backing = FacePlane( new Transform( front, body.Rotation ), 0f, extent, plane );
		if ( !CircuitPlacement.IsFinite( backing.Position ) || !CircuitPlacement.IsFinite( backing.Rotation ) ||
			!CircuitPlacement.IsFinite( backing.Scale ) || backing.Scale.x <= 0 ) return invalid;
		return backing;
	}

	/// <summary>Top-left pixel centre and axes as seen looking into the front of the screen.</summary>
	public static Transform PixelGrid( Transform face, float width, int side )
	{
		var view = Rotation.LookAt( -face.Rotation.Up, -face.Rotation.Forward );
		var inset = (width - width / side) * 0.5f;
		var corner = face.Position + face.Rotation.Up * 0.25f + (view.Up - view.Right) * inset;
		return new Transform( corner, view, face.Scale / side );
	}

	protected override void OnUpdate()
	{
		if ( !CircuitView.Near( WorldPosition ) ) return;
		var side = FrameSide();
		var plane = Model.Plane;
		if ( plane is null || plane.IsError ) return;
		if ( !triedSolid )
		{
			triedSolid = true;
			solid = Material.Load( "materials/dev/primary_white_emissive.vmat" );
		}
		if ( solid is null || solid.IsError ) return;

		var housing = GetComponent<ModelRenderer>()?.Model;
		var face = Backing( WorldTransform, housing, Width, plane );
		if ( face.Scale.x <= 0 ) return;
		var width = face.Scale.x * Math.Max( 1f, plane.Bounds.Size.x );
		// Zero-duration, depth-tested, no shadows. Black pixels need no separate draw.
		DebugOverlay.Model( plane, Color.Black, 0f, face, false, false, solid );

		if ( side <= 0 || side * side != decoded.Length ) return;

		var pixel = width / side;
		var grid = PixelGrid( face, width, side );
		var across = grid.Rotation.Right * pixel;
		var down = -grid.Rotation.Up * pixel;

		for ( var i = 0; i < decoded.Length; i++ )
		{
			var rgb = decoded[i];
			if ( rgb == 0 ) continue;

			var position = grid.Position + across * (i % side) + down * (i / side);
			var color = new Color( ((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f );
			DebugOverlay.Model( plane, color, 0f, new Transform( position, face.Rotation, grid.Scale ), false, false, solid );
		}
	}
}
