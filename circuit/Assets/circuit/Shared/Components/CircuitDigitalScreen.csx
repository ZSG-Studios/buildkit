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

	// Model.Plane carries a development texture. Override it with uniform white, so the tint is the backing's whole
	// colour. The picture draws with a copy of the same material, holding its own texture.
	Material solid;
	bool triedSolid;

	// The black backing first, then the picture: one sheet and one small texture for every pixel. Kept between
	// frames, and not drawn through DebugOverlay: cameras of ours leave that out, and a Video Screen must show it.
	readonly List<SceneObject> planes = new();
	Texture texture;
	Material ink;
	Transform drawnFace;
	int[] drawnPixels;
	int drawnSide;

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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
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
		set { if ( MayEditSettings( Rpc.Caller ) ) width = Clean( value, 8, 256, 48 ); }
	}

	/// <summary>Whether On is wired and off: nothing is drawn. Set by the host.</summary>
	[Sync( SyncFlags.FromHost )]
	public bool Dark { get; set; }

	/// <summary>The wired Width; 0 while none is wired. Set by the host.</summary>
	[Sync( SyncFlags.FromHost )]
	public float WiredWidth { get; set; }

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
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "Width", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
	}

	protected override void Evaluate()
	{
		Dark = !SettingBool( "On", true );
		WiredWidth = IsWired( "Width" ) ? (float)Math.Clamp( Number( "Width" ), 8, 256 ) : 0;
		Set( "Active", !Dark );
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

	/// <summary>What is drawn now: the backing, then the picture once one was sent. Empty while nothing shows.</summary>
	public IReadOnlyList<SceneObject> Planes => planes;

	/// <summary>The picture's texture, a texel for each pixel. Null while there is no picture to show.</summary>
	public Texture PictureTexture => texture;

	/// <summary>How many texels were written after the texture was made, for tests and diagnostics.</summary>
	public int TexelsWritten { get; set; }

	protected override void OnUpdate() => RefreshPlanes();

	/// <summary>Brings the planes up to date with the picture, the settings and where the part is.</summary>
	public void RefreshPlanes()
	{
		if ( !DrawPlanes() ) ClearPlanes();
	}

	protected override void OnDisabled()
	{
		ClearPlanes();
		base.OnDisabled();
	}

	void ClearPlanes()
	{
		ClearPicture();
		foreach ( var item in planes )
			if ( item.IsValid() ) item.Delete();
		planes.Clear();
	}

	void ClearPicture()
	{
		if ( planes.Count > 1 )
		{
			if ( planes[1].IsValid() ) planes[1].Delete();
			planes.RemoveAt( 1 );
		}
		ink?.ReleaseCopy();
		ink = null;
		texture?.Dispose();
		texture = null;
		drawnPixels = null;
		drawnSide = 0;
	}

	// Returns false when nothing may show.
	bool DrawPlanes()
	{
		if ( Dark || !CircuitView.Near( WorldPosition ) ) return false;
		var side = FrameSide();
		var plane = Model.Plane;
		if ( plane is null || plane.IsError ) return false;
		if ( !triedSolid )
		{
			triedSolid = true;
			solid = Material.Load( "materials/dev/primary_white_emissive.vmat" );
		}
		if ( solid is null || solid.IsError ) return false;

		var housing = GetComponent<ModelRenderer>()?.Model;
		var face = Backing( WorldTransform, housing, WiredWidth > 0 ? WiredWidth : Width, plane );
		if ( face.Scale.x <= 0 ) return false;
		if ( planes.Count > 0 && !planes[0].IsValid() ) ClearPlanes();
		var moved = planes.Count == 0 || drawnFace != face;
		drawnFace = face;
		if ( planes.Count == 0 ) planes.Add( Place( plane, face, solid, Color.Black ) );
		else if ( moved ) planes[0].Transform = face;

		if ( side <= 0 || side * side != decoded.Length )
		{
			ClearPicture();
			return true;
		}

		// The sheet lies a quarter unit in front of the backing at every size.
		var front = new Transform( face.Position + face.Rotation.Up * (0.25f * (1f - face.Scale.x)), face.Rotation, face.Scale );
		if ( planes.Count < 2 || !planes[1].IsValid() || drawnSide != side )
		{
			ClearPicture();
			texture = CircuitPixelSheet.Picture( decoded, side );
			ink = solid.CreateCopy();
			ink.Set( "g_tColor", texture );
			planes.Add( Place( CircuitPixelSheet.Sheet( side, plane, solid ), front, ink, Color.White ) );
			drawnPixels = decoded;
			drawnSide = side;
			return true;
		}

		if ( moved ) planes[1].Transform = front;
		if ( drawnPixels == decoded ) return true;
		for ( var i = 0; i < decoded.Length; i++ )
		{
			if ( decoded[i] == drawnPixels[i] ) continue;
			texture.Update( CircuitPixelSheet.Texel( decoded[i] ), i % side, i / side );
			TexelsWritten++;
		}
		drawnPixels = decoded;
		return true;
	}

	// Depth-tested, no shadows.
	SceneObject Place( Model model, Transform at, Material material, Color color )
	{
		var item = new SceneObject( Scene.SceneWorld, model, at );
		item.Flags.CastShadows = false;
		item.Flags.IncludeInCubemap = false;
		item.SetMaterialOverride( material );
		item.ColorTint = color;
		return item;
	}
}
