// Draft Workshop covers. The frame (banners, fonts, title block) is ported from the
// compose code that made the live Buildkit covers; every picture is a render in the shared look (cover_scene.py).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;

public static class Covers
{
	static Color C( string s, int a = 255 ) { return Color.FromArgb( a, ColorTranslator.FromHtml( "#" + s ) ); }
	static SolidBrush B( string s, int a = 255 ) { return new SolidBrush( C( s, a ) ); }
	static PointF[] Pts( params float[] a ) { return Enumerable.Range( 0, a.Length / 2 ).Select( i => new PointF( a[2 * i], a[2 * i + 1] ) ).ToArray(); }

	static Graphics Canvas( Bitmap b )
	{
		var g = Graphics.FromImage( b );
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		g.PixelOffsetMode = PixelOffsetMode.HighQuality;
		g.TextRenderingHint = TextRenderingHint.AntiAlias;
		return g;
	}

	static GraphicsPath Round( float x, float y, float w, float h, float r )
	{
		var p = new GraphicsPath();
		float d = r * 2;
		p.AddArc( x, y, d, d, 180, 90 ); p.AddArc( x + w - d, y, d, d, 270, 90 );
		p.AddArc( x + w - d, y + h - d, d, d, 0, 90 ); p.AddArc( x, y + h - d, d, d, 90, 90 );
		p.CloseFigure();
		return p;
	}

	static void Text( Graphics g, string s, string font, float size, float cx, float cy, string fill, float outline )
	{
		using ( var p = new GraphicsPath() )
		using ( var family = new FontFamily( font ) )
		{
			p.AddString( s, family, 0, size, new PointF( 0, 0 ), StringFormat.GenericTypographic );
			var r = p.GetBounds();
			using ( var m = new Matrix() ) { m.Translate( cx - r.X - r.Width / 2, cy - r.Y - r.Height / 2 ); p.Transform( m ); }
			using ( var pen = new Pen( C( "05080F" ), outline ) { LineJoin = LineJoin.Round } ) g.DrawPath( pen, p );
			g.FillPath( B( fill ), p );
		}
	}

	// The picture's own shape in one colour, spread a little: a soft shadow, or a glow.
	static void Halo( Graphics g, Bitmap image, RectangleF to, float dx, float dy, float spread, Color colour )
	{
		using ( var attr = new ImageAttributes() )
		{
			attr.SetColorMatrix( new ColorMatrix( new[] {
				new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 },
				new float[] { 0, 0, 0, colour.A / 255f / 9f, 0 }, new float[] { colour.R / 255f, colour.G / 255f, colour.B / 255f, 0, 1 } } ) );
			for ( int i = 0; i < 24; i++ )
			{
				double turn = i * Math.PI / 12;
				float reach = spread * ( i % 2 == 0 ? 1f : 0.5f );
				var at = new Rectangle( (int)( to.X + dx + Math.Cos( turn ) * reach ), (int)( to.Y + dy + Math.Sin( turn ) * reach ), (int)to.Width, (int)to.Height );
				g.DrawImage( image, at, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attr );
			}
		}
	}

	static void Label( Graphics g, string s, float x, float y, float width, float height, string color, string font, float skew, int border )
	{
		using ( var p = new GraphicsPath() )
		using ( var family = new FontFamily( font ) )
		{
			p.AddString( s, family, 0, 160, new PointF( 0, 0 ), StringFormat.GenericTypographic );
			var a = p.GetBounds();
			using ( var m = new Matrix( width / a.Width, 0, -skew, height / a.Height, x - a.Left * width / a.Width + skew * ( a.Top + a.Height / 2 ), y - a.Top * height / a.Height ) )
				p.Transform( m );
			if ( border > 0 )
			{
				var t = g.Save();
				g.TranslateTransform( 0, 10 );
				using ( var pen = new Pen( C( "071527" ), border + 4 ) { LineJoin = LineJoin.Round } ) g.DrawPath( pen, p );
				g.FillPath( B( "071527" ), p );
				g.Restore( t );
				using ( var pen = new Pen( C( "071527" ), border ) { LineJoin = LineJoin.Round } ) g.DrawPath( pen, p );
			}
			g.FillPath( B( color ), p );
		}
	}

	// The signature, the same on every cover: a near-black ground lit in the addon's one colour, a thin frame with
	// two cut corners, a stepped name plate and the three-block mark. DEV and Release differ only in tag and stripe.
	const string Ink = "070A12";

	static Color Mix( Color a, Color b, float t ) { return Color.FromArgb( (int)( a.R + ( b.R - a.R ) * t ), (int)( a.G + ( b.G - a.G ) * t ), (int)( a.B + ( b.B - a.B ) * t ) ); }

	static void Glow( Graphics g, float cx, float cy, float rx, float ry, Color colour )
	{
		using ( var p = new GraphicsPath() )
		{
			p.AddEllipse( cx - rx, cy - ry, rx * 2, ry * 2 );
			using ( var br = new PathGradientBrush( p ) { CenterColor = colour, SurroundColors = new[] { Color.FromArgb( 0, colour ) }, CenterPoint = new PointF( cx, cy ) } )
			{
				var blend = new Blend { Positions = new[] { 0f, 0.35f, 0.7f, 1f }, Factors = new[] { 0f, 0.18f, 0.66f, 1f } };
				br.Blend = blend;
				g.FillPath( br, p );
			}
		}
	}

	// A soft copy: drawn small, then drawn large again.
	static Bitmap Soft( Bitmap source, int width, int height, int by )
	{
		var small = new Bitmap( width / by, height / by, PixelFormat.Format32bppPArgb );
		using ( var g = Canvas( small ) ) g.DrawImage( source, 0, 0, small.Width, small.Height );
		var big = new Bitmap( width, height, PixelFormat.Format32bppPArgb );
		using ( var g = Canvas( big ) )
		using ( var edge = new ImageAttributes() )
		{
			edge.SetWrapMode( WrapMode.TileFlipXY );
			g.DrawImage( small, new Rectangle( 0, 0, width, height ), 0, 0, small.Width, small.Height, GraphicsUnit.Pixel, edge );
		}
		small.Dispose();
		return big;
	}

	// Adds light: target = screen(target, light * strength).
	static void Screen( Bitmap target, Bitmap light, float strength )
	{
		var all = new Rectangle( 0, 0, target.Width, target.Height );
		var t = target.LockBits( all, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb );
		var l = light.LockBits( all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb );
		var a = new byte[t.Stride * t.Height];
		var c = new byte[a.Length];
		Marshal.Copy( t.Scan0, a, 0, a.Length );
		Marshal.Copy( l.Scan0, c, 0, c.Length );
		for ( int i = 0; i < a.Length; i += 4 )
			for ( int k = 0; k < 3; k++ )
			{
				int add = Math.Min( 255, (int)( c[i + k] * c[i + 3] / 255 * strength ) );
				a[i + k] = (byte)( 255 - ( 255 - a[i + k] ) * ( 255 - add ) / 255 );
			}
		Marshal.Copy( a, 0, t.Scan0, a.Length );
		target.UnlockBits( t );
		light.UnlockBits( l );
	}

	// The three stacked blocks: the mark of these addons.
	static void Mark( Graphics g, float x, float y, float size, Color colour )
	{
		float block = size * 0.46f, gap = size * 0.08f;
		using ( var solid = new SolidBrush( colour ) )
		{
			g.FillRectangle( Brushes.White, x, y + block + gap, block, block );
			g.FillRectangle( Brushes.White, x + block + gap, y + block + gap, block, block );
			g.FillPolygon( solid, Pts( x + ( block + gap ) / 2, y, x + ( block + gap ) / 2 + block * 0.72f, y, x + ( block + gap ) / 2 + block, y + block * 0.28f, x + ( block + gap ) / 2 + block, y + block, x + ( block + gap ) / 2, y + block ) );
		}
	}

	// Draws one picture: w x h, u the scale of the lettering against the 1024 cover, the name on one or two rows.
	static void Cover( string art, string dest, int w, int h, float u, string[] title, float titleWidth, string line, string hex, bool dev )
	{
		var accent = C( hex );
		var ink = C( Ink );
		var channel = C( dev ? "FF8A1E" : "DCEBFF" );
		using ( var b = new Bitmap( w * 2, h * 2, PixelFormat.Format32bppArgb ) )
		{
			float band = ( title.Length == 1 ? 262 : 402 ) * u, top = h - band;
			using ( var g = Canvas( b ) )
			{
				g.ScaleTransform( 2, 2 );
				g.Clear( Mix( ink, accent, 0.07f ) );
				float mid = top * 0.54f, reach = Math.Max( w * 0.62f, top * 0.78f );
				Glow( g, w / 2f, mid, reach * 1.25f, reach * 1.1f, Mix( ink, accent, 0.55f ) );
				Glow( g, w / 2f, mid, reach * 0.62f, reach * 0.55f, Color.FromArgb( 215, Mix( accent, Color.White, 0.18f ) ) );
				for ( int i = 0; i < 18; i++ )                       // faint rays from behind the object
				{
					double turn = i * Math.PI / 9 + 0.11, half = 0.055;
					float far = w + h;
					g.FillPolygon( B( "FFFFFF", 9 ), Pts( w / 2f, mid, w / 2f + far * (float)Math.Cos( turn - half ), mid + far * (float)Math.Sin( turn - half ), w / 2f + far * (float)Math.Cos( turn + half ), mid + far * (float)Math.Sin( turn + half ) ) );
				}
				Glow( g, w / 2f, top - 22 * u, w * 0.46f, 58 * u, Color.FromArgb( 190, ink ) );   // the floor under it
			}

			using ( var image = new Bitmap( art ) )
			{
				int x1 = image.Width, y1 = image.Height, x2 = 0, y2 = 0;
				for ( int y = 0; y < image.Height; y += 2 )
					for ( int x = 0; x < image.Width; x += 2 )
						if ( image.GetPixel( x, y ).A > 85 ) { x1 = Math.Min( x, x1 ); x2 = Math.Max( x, x2 ); y1 = Math.Min( y1, y ); y2 = Math.Max( y, y2 ); }
				float boxTop = 112 * u, boxBottom = top - 20 * u;
				float sc = Math.Min( ( w - 62 * u ) / ( x2 - x1 ), ( boxBottom - boxTop ) / ( y2 - y1 ) );
				var to = new RectangleF( w / 2f - ( x2 + x1 ) * sc / 2, ( boxTop + boxBottom ) / 2 - ( y2 + y1 ) * sc / 2, image.Width * sc, image.Height * sc );
				var placed = new RectangleF( to.X * 2, to.Y * 2, to.Width * 2, to.Height * 2 );

				// The object's own shape glowing in the accent behind it, then its shadow, then itself.
				using ( var shape = new Bitmap( w * 2, h * 2 ) )
				{
					using ( var g = Canvas( shape ) ) Halo( g, image, placed, 0, 0, 34 * u, Color.FromArgb( 255, Mix( accent, Color.White, 0.45f ) ) );
					using ( var soft = Soft( shape, w * 2, h * 2, 12 ) )
					using ( var g = Canvas( b ) ) g.DrawImage( soft, 0, 0, w * 2, h * 2 );
				}
				using ( var shape = new Bitmap( w * 2, h * 2 ) )
				{
					using ( var g = Canvas( shape ) ) Halo( g, image, placed, 0, 34 * u, 10 * u, Color.FromArgb( 235, 0, 0, 6 ) );
					using ( var soft = Soft( shape, w * 2, h * 2, 10 ) )
					using ( var g = Canvas( b ) ) g.DrawImage( soft, 0, 0, w * 2, h * 2 );
				}
				using ( var g = Canvas( b ) ) g.DrawImage( image, placed );

				var glowFile = art.Substring( 0, art.Length - 4 ) + "_glow.png";
				if ( File.Exists( glowFile ) )
					using ( var lamps = new Bitmap( glowFile ) )
					using ( var layer = new Bitmap( w * 2, h * 2 ) )
					{
						using ( var g = Canvas( layer ) ) { g.Clear( Color.Black ); g.DrawImage( lamps, placed ); }
						foreach ( var pass in new[] { new[] { 6f, 0.75f }, new[] { 16f, 0.85f }, new[] { 40f, 0.7f } } )
							using ( var soft = Soft( layer, w * 2, h * 2, (int)pass[0] ) )
								Screen( b, soft, pass[1] );
					}
			}

			using ( var g = Canvas( b ) )
			{
				g.ScaleTransform( 2, 2 );
				// Name plate with its step on the left.
				var plate = Pts( 0, top, w * 0.30f, top, w * 0.30f + 30 * u, top - 30 * u, w, top - 30 * u, w, h, 0, h );
				g.FillPolygon( B( Ink ), plate );
				using ( var pen = new Pen( accent, 9 * u ) { LineJoin = LineJoin.Miter } ) g.DrawLines( pen, plate.Take( 4 ).ToArray() );

				float y0 = top + 12 * u;
				foreach ( var word in title )
				{
					Label( g, word, w / 2f - titleWidth * u / 2, y0, titleWidth * u, 136 * u, "FFFFFF", "Impact", 0.1f, 0 );
					y0 += 152 * u;
				}
				float lineWidth = Math.Min( line.Length * 36f, 890 ) * u;
				Label( g, line, w / 2f - lineWidth / 2, y0 + 4 * u, lineWidth, 46 * u, hex, "Segoe UI Black", 0.024f, 0 );

				// The frame: inset, two corners cut.
				float m = 14 * u, cut = 44 * u;
				using ( var pen = new Pen( accent, 7 * u ) )
					g.DrawPolygon( pen, Pts( m + cut, m, w - m, m, w - m, h - m - cut, w - m - cut, h - m, m, h - m, m, m + cut ) );
				g.FillPolygon( B( Ink ), Pts( 0, 0, m + cut - 6 * u, 0, 0, m + cut - 6 * u ) );
				g.FillPolygon( B( Ink ), Pts( w, h, w - m - cut + 6 * u, h, w, h - m - cut + 6 * u ) );

				// Mark and family name, top left.
				g.FillPolygon( B( Ink ), Pts( m, m + cut, m + cut, m, 430 * u, m, 396 * u, 104 * u, m, 104 * u ) );
				Mark( g, 42 * u, 34 * u, 56 * u, accent );
				Label( g, "BUILDKIT", 116 * u, 34 * u, 240 * u, 34 * u, "FFFFFF", "Arial Black", 0.038f, 0 );
				Label( g, "BY ZSG STUDIOS", 116 * u, 75 * u, 190 * u, 15 * u, hex, "Segoe UI Black", 0.02f, 0 );

				// The channel: a tag top right and a stripe at the bottom.
				float tagWidth = ( dev ? 188 : 262 ) * u, left = w - m - tagWidth;
				using ( var fill = new SolidBrush( channel ) )
				{
					g.FillPolygon( fill, Pts( left + 30 * u, m, w - m, m, w - m, 100 * u, left, 100 * u ) );
					Label( g, dev ? "DEV" : "RELEASE", left + 42 * u, 36 * u, tagWidth - 66 * u, 42 * u, Ink, "Arial Black", 0.03f, 0 );
					if ( dev )
						for ( float i = 34 * u; i < w - 110 * u; i += 46 * u ) g.FillPolygon( fill, Pts( i, h - m - 4 * u, i + 18 * u, h - m - 24 * u, i + 42 * u, h - m - 24 * u, i + 24 * u, h - m - 4 * u ) );
					else
						g.FillRectangle( fill, 34 * u, h - m - 17 * u, w - 144 * u, 12 * u );
				}
			}

			using ( var final = new Bitmap( w, h ) )
			{
				using ( var d = Canvas( final ) ) d.DrawImage( b, 0, 0, w, h );
				final.Save( dest, ImageFormat.Png );
			}
		}
	}

	const string ExtenderLine = "MORE POWER FOR ADDONS", ExtenderColour = "C3D4F0";

	static void Extender( string root )
	{
		var source = Path.Combine( root, "source" );
		var dir = Path.Combine( root, "Extender" );
		Directory.CreateDirectory( dir );

		var art = Path.Combine( source, "extender.png" );
		{
			// Release in the folder the upload names, DEV beside it.
			foreach ( bool dev in new[] { false, true } )
			{
				var to = dev ? Path.Combine( dir, "DEV" ) : dir;
				Directory.CreateDirectory( to );
				Cover( art, Path.Combine( to, "thumb-square.png" ), 1024, 1024, 1f, new[] { "SANDBOX EXTENDER" }, 930, ExtenderLine, ExtenderColour, dev );
				Cover( art, Path.Combine( to, "thumb-wide.png" ), 910, 512, 0.6f, new[] { "SANDBOX EXTENDER" }, 930, ExtenderLine, ExtenderColour, dev );
				Cover( art, Path.Combine( to, "thumb-tall.png" ), 510, 910, 0.5f, new[] { "SANDBOX", "EXTENDER" }, 880, ExtenderLine, ExtenderColour, dev );
			}
		}

		// Loading picture: as plain as Sandbox's, the render and the name. The engine adds its own title card and vignette.
		// The menu cover-fits it: the name stays inside the middle that 4:3 and 32:9 screens keep.
		using ( var scene = new Bitmap( Path.Combine( source, "extender_loading.png" ) ) )
		using ( var loading = new Bitmap( 3840, 2160 ) )
		{
			using ( var g = Canvas( loading ) )
			{
				g.DrawImage( scene, 0, 0, 3840, 2160 );
				Label( g, "SANDBOX EXTENDER", 620, 560, 2600, 270, "FFFFFF", "Impact", 0f, 0 );
			}
			var jpeg = ImageCodecInfo.GetImageEncoders().First( e => e.FormatID == ImageFormat.Jpeg.Guid );
			using ( var quality = new EncoderParameters( 1 ) )
			{
				quality.Param[0] = new EncoderParameter( System.Drawing.Imaging.Encoder.Quality, 92L );
				loading.Save( Path.Combine( dir, "loading.jpg" ), jpeg, quality );
			}
		}

		using ( var sheet = new Bitmap( 1840, 2056 ) )
		{
			using ( var g = Canvas( sheet ) )
			{
				g.Clear( C( "202020" ) );
				var places = new[] { new Rectangle( 0, 0, 1024, 1024 ), new Rectangle( 1032, 0, 808, 455 ), new Rectangle( 1032, 463, 314, 561 ), new Rectangle( 1354, 463, 486, 273 ) };
				var names = new[] { "thumb-square.png", "thumb-wide.png", "thumb-tall.png", "loading.jpg" };
				for ( int i = 0; i < names.Length; i++ )
					{
						using ( var im = new Bitmap( Path.Combine( dir, names[i] ) ) ) g.DrawImage( im, places[i] );
						if ( i < 3 ) using ( var im = new Bitmap( Path.Combine( dir, "DEV", names[i] ) ) ) g.DrawImage( im, places[i].X, places[i].Y + 1032, places[i].Width, places[i].Height );
					}
			}
			sheet.Save( Path.Combine( dir, "Review.png" ), ImageFormat.Png );
		}
	}

	// Every cover but the Extender's: name, what it does, its one colour, the name's width.
	static readonly string[][] List =
	{
		new[] { "Circuit", "WIRE CONTROLS & LOGIC", "2EF08C", "780" },
		new[] { "Access", "PICK & HACK DOOR LOCKS", "22D8F0", "720" },
		new[] { "Blueprint", "COPY, SAVE & PASTE BUILDS", "4C82FF", "900" },
		new[] { "Stack", "REPEAT PROPS IN STEPS", "FF8A1E", "580" },
		new[] { "Align", "SNAP POINT TO POINT", "A866FF", "540" },
		new[] { "Surface", "EDIT PROP MATERIALS", "C2F22E", "780" },
		new[] { "Sign", "PLACE TEXT SCREENS", "FF4FC0", "480" },
		new[] { "Safeguard", "PLAYER & PROP PROTECTION", "FF4650", "920" },
		new[] { "Kestrel", "TURN GUNS INTO TURRETS", "FFC11E", "740" },
	};

	// <name>/Release.png and DEV.png from source/<name>.png, a render made with cover_scene.py.
	// name picks one addon; null does all of them and the Extender.
	public static void All( string root, string name = null )
	{
		foreach ( var item in List.Where( x => name == null || x[0] == name ) )
		{
			Directory.CreateDirectory( Path.Combine( root, item[0] ) );
			var art = Path.Combine( root, "source", item[0].ToLowerInvariant() + ".png" );
			foreach ( bool dev in new[] { false, true } )
				Cover( art, Path.Combine( root, item[0], dev ? "DEV.png" : "Release.png" ), 1024, 1024, 1f, new[] { item[0].ToUpperInvariant() }, int.Parse( item[3] ), item[1], item[2], dev );
		}
		if ( name != null && name != "Extender" ) return;
		Extender( root );
		if ( name == null ) Review( root );
	}

	// Review.png: all ten, DEV above Release.
	static void Review( string root )
	{
		var names = new[] { "Extender", "Circuit", "Access", "Blueprint", "Stack", "Align", "Surface", "Sign", "Safeguard", "Kestrel" };
		const int tile = 400, gap = 12, pair = tile * 2 + gap;
		using ( var sheet = new Bitmap( 5 * tile + 6 * gap, 2 * pair + 3 * gap * 2 + 2 * ( 128 + gap ) + gap ) )
		{
			using ( var g = Canvas( sheet ) )
			{
				g.Clear( C( "17191D" ) );
				for ( int i = 0; i < names.Length; i++ )
					for ( int row = 0; row < 2; row++ )
					{
						bool dev = row == 0;
						var file = names[i] == "Extender"
							? Path.Combine( root, "Extender", dev ? "DEV/thumb-square.png" : "thumb-square.png" )
							: Path.Combine( root, names[i], dev ? "DEV.png" : "Release.png" );
						using ( var im = new Bitmap( file ) )
							g.DrawImage( im, gap + i % 5 * ( tile + gap ), gap * 2 + i / 5 * ( pair + gap * 3 ) + row * ( tile + gap ), tile, tile );
					}
			}
			// The same covers at 128 pixels, DEV above Release, as a small list shows them.
			using ( var g = Canvas( sheet ) )
				for ( int i = 0; i < names.Length; i++ )
					for ( int row = 0; row < 2; row++ )
					{
						bool dev = row == 0;
						var file = names[i] == "Extender"
							? Path.Combine( root, "Extender", dev ? "DEV/thumb-square.png" : "thumb-square.png" )
							: Path.Combine( root, names[i], dev ? "DEV.png" : "Release.png" );
						int across = ( sheet.Width - 10 * 128 - 9 * gap ) / 2;
						using ( var im = new Bitmap( file ) )
							g.DrawImage( im, across + i * ( 128 + gap ), 2 * pair + 3 * gap * 2 + row * ( 128 + gap ), 128, 128 );
					}
			sheet.Save( Path.Combine( root, "Review.png" ), ImageFormat.Png );
		}
	}
}
