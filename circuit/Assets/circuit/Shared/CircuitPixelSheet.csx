/// <summary>The grid meshes kept for every Pixels screen on this machine, and the colour conversion they need.</summary>
public sealed class CircuitPixelSheetState
{
	public readonly Dictionary<int, Model> Sheets = new();
	public readonly byte[] Stored = new byte[256];
	public bool Filled;
}

/// <summary>
/// One mesh with a square for each pixel of a Pixels screen. Every square reads the middle of its own texel, so the
/// picture is one small texture and its pixels keep hard edges however large they are.
/// </summary>
public static class CircuitPixelSheet
{
	static readonly CircuitPixelSheetState state = new();

	/// <summary>The sheet for this many pixels a side, as large as <paramref name="plane"/>. Shared by all screens.</summary>
	public static Model Sheet( int side, Model plane, Material material )
	{
		if ( state.Sheets.TryGetValue( side, out var known ) && known.IsValid() ) return known;
		var span = plane.Bounds.Size.x;
		var grid = CircuitDigitalScreen.PixelGrid( new Transform( Vector3.Zero, Rotation.Identity, 1 ), span, side );
		var across = grid.Rotation.Right * (span / side);
		var down = -grid.Rotation.Up * (span / side);
		var points = new List<Vertex>();
		var order = new List<int>();
		for ( var i = 0; i < side * side; i++ )
		{
			var middle = grid.Position + across * (i % side) + down * (i / side);
			var texel = new Vector4( (i % side + 0.5f) / side, (i / side + 0.5f) / side, 0, 0 );
			var first = points.Count;
			points.Add( Corner( middle - across * 0.5f - down * 0.5f, texel ) );
			points.Add( Corner( middle + across * 0.5f - down * 0.5f, texel ) );
			points.Add( Corner( middle + across * 0.5f + down * 0.5f, texel ) );
			points.Add( Corner( middle - across * 0.5f + down * 0.5f, texel ) );
			order.Add( first );
			order.Add( first + 2 );
			order.Add( first + 1 );
			order.Add( first + 2 );
			order.Add( first );
			order.Add( first + 3 );
		}
		var mesh = new Mesh( material );
		mesh.CreateVertexBuffer<Vertex>( points.Count, points );
		mesh.CreateIndexBuffer( order.Count, order );
		mesh.Bounds = new BBox( new Vector3( -span * 0.5f, -span * 0.5f, 0 ), new Vector3( span * 0.5f, span * 0.5f, 1 ) );
		var sheet = Model.Builder.AddMesh( mesh ).Create();
		state.Sheets[side] = sheet;
		return sheet;
	}

	static Vertex Corner( Vector3 at, Vector4 texel ) => new Vertex( at, Vector3.Up, Vector3.Forward, texel ) { Color = Color.White };

	/// <summary>
	/// The texture byte that shows as brightness <paramref name="value"/> of 255. The engine brightens dark colour
	/// textures as pictures need; a pixel's number is its light, so this takes that back.
	/// </summary>
	public static byte Stored( int value )
	{
		if ( !state.Filled )
		{
			for ( var i = 0; i < 256; i++ )
			{
				var light = i / 255.0;
				var kept = light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow( light, 1 / 2.4 ) - 0.055;
				state.Stored[i] = (byte)Math.Round( 255 * kept );
			}
			state.Filled = true;
		}
		return state.Stored[value & 255];
	}

	/// <summary>A pixel (0xRRGGBB) as the texture keeps it.</summary>
	public static Color32 Texel( int rgb ) => new Color32( Stored( rgb >> 16 ), Stored( rgb >> 8 ), Stored( rgb ), (byte)255 );

	/// <summary>A new texture showing <paramref name="pixels"/>. Whoever asks for it disposes it.</summary>
	public static Texture Picture( int[] pixels, int side )
	{
		var bytes = new byte[side * side * 4];
		for ( var i = 0; i < side * side; i++ )
		{
			var rgb = pixels[i];
			bytes[i * 4] = Stored( rgb >> 16 );
			bytes[i * 4 + 1] = Stored( rgb >> 8 );
			bytes[i * 4 + 2] = Stored( rgb );
			bytes[i * 4 + 3] = (byte)255;
		}
		return Texture.Create( side, side ).WithName( "circuit_pixels" ).WithDynamicUsage().WithData( bytes ).Finish();
	}
}
