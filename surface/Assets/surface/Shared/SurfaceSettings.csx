using System.Text.Json.Nodes;

/// <summary>
/// How one material should look. A value at its neutral setting is left as the material has it.
/// Everything here is written to a material copy, except <see cref="Material"/>, which picks what is copied.
/// </summary>
public sealed class SurfaceSettings
{
	/// <summary>The longest material path or package ident accepted.</summary>
	public const int MaxPath = 256;

	/// <summary>A material path or cloud ident; "" keeps the prop's own material.</summary>
	public string Material { get; set; } = "";

	public Color Tint { get; set; } = Color.White;
	public float Brightness { get; set; } = 1f;
	public Vector2 Scale { get; set; } = Vector2.One;
	public Vector2 Offset { get; set; } = Vector2.Zero;
	public Vector2 Scroll { get; set; } = Vector2.Zero;

	/// <summary>The roughness exponent: above 1 is glossier, 0 is fully rough.</summary>
	public float Gloss { get; set; } = 1f;

	/// <summary>Whether <see cref="Metalness"/> replaces the material's metalness (and its metalness texture).</summary>
	public bool UseMetalness { get; set; }
	public float Metalness { get; set; }

	/// <summary>0 is flat, 1 is the material's own normal map.</summary>
	public float NormalStrength { get; set; } = 1f;

	/// <summary>Glow strength in stops (the shader applies 2 to this power); 0 or less is off.</summary>
	public float Glow { get; set; }
	public Color GlowColor { get; set; } = Color.White;

	/// <summary>1 is opaque.</summary>
	public float Opacity { get; set; } = 1f;

	/// <summary>Whether a material copy is needed (something besides the material swap is set).</summary>
	public bool Changes()
		=> Tint != Color.White || Brightness != 1f || Scale != Vector2.One || Offset != Vector2.Zero || Scroll != Vector2.Zero
			|| Gloss != 1f || UseMetalness || NormalStrength != 1f || Glow > 0f || Opacity < 1f;

	/// <summary>Whether these settings do nothing at all.</summary>
	public bool IsNeutral() => Material == "" && !Changes();

	/// <summary>The values that are not neutral, in a fixed order, so equal settings give equal text.</summary>
	public JsonObject ToNode()
	{
		var node = new JsonObject();
		if ( Material != "" ) node["material"] = Material;
		if ( Tint != Color.White ) node["tint"] = SurfaceText.Color( Tint );
		if ( Brightness != 1f ) node["brightness"] = SurfaceText.Number( Brightness );
		if ( Scale != Vector2.One ) node["scale"] = SurfaceText.Vector( Scale );
		if ( Offset != Vector2.Zero ) node["offset"] = SurfaceText.Vector( Offset );
		if ( Scroll != Vector2.Zero ) node["scroll"] = SurfaceText.Vector( Scroll );
		if ( Gloss != 1f ) node["gloss"] = SurfaceText.Number( Gloss );
		if ( UseMetalness ) node["metalness"] = SurfaceText.Number( Metalness );
		if ( NormalStrength != 1f ) node["normal"] = SurfaceText.Number( NormalStrength );
		if ( Glow > 0f )
		{
			node["glow"] = SurfaceText.Number( Glow );
			node["glow_color"] = SurfaceText.Color( GlowColor );
		}
		if ( Opacity < 1f ) node["opacity"] = SurfaceText.Number( Opacity );
		return node;
	}

	public string Write() => ToNode().ToJsonString();

	/// <summary>Settings from <see cref="ToNode"/>'s form. Anything missing or unreadable stays neutral.</summary>
	public static SurfaceSettings From( JsonNode node )
	{
		var settings = new SurfaceSettings();
		if ( node is not JsonObject values ) return settings;

		settings.Material = SurfaceText.Path( SurfaceText.Get( values, "material" ) );
		settings.Tint = SurfaceText.ReadColor( SurfaceText.Get( values, "tint" ), Color.White );
		settings.Brightness = SurfaceText.ReadNumber( SurfaceText.Get( values, "brightness" ), 1f );
		settings.Scale = SurfaceText.ReadVector( SurfaceText.Get( values, "scale" ), Vector2.One );
		settings.Offset = SurfaceText.ReadVector( SurfaceText.Get( values, "offset" ), Vector2.Zero );
		settings.Scroll = SurfaceText.ReadVector( SurfaceText.Get( values, "scroll" ), Vector2.Zero );
		settings.Gloss = SurfaceText.ReadNumber( SurfaceText.Get( values, "gloss" ), 1f );
		var metalness = SurfaceText.Get( values, "metalness" );
		settings.UseMetalness = metalness != "";
		settings.Metalness = SurfaceText.ReadNumber( metalness, 0f );
		settings.NormalStrength = SurfaceText.ReadNumber( SurfaceText.Get( values, "normal" ), 1f );
		settings.Glow = SurfaceText.ReadNumber( SurfaceText.Get( values, "glow" ), 0f );
		settings.GlowColor = SurfaceText.ReadColor( SurfaceText.Get( values, "glow_color" ), Color.White );
		settings.Opacity = SurfaceText.ReadNumber( SurfaceText.Get( values, "opacity" ), 1f );
		return settings;
	}

	public static SurfaceSettings Read( string text ) => From( SurfaceText.Parse( text ) );

	/// <summary>Every value brought within the host's ranges.</summary>
	public SurfaceSettings Clamp( SurfaceRanges ranges )
	{
		var scale = ranges.MaxScale;
		return new SurfaceSettings
		{
			Material = SurfaceText.Path( Material ),
			Tint = SurfaceText.Unit( Tint ),
			Brightness = Math.Clamp( Brightness, 0f, ranges.MaxBrightness ),
			Scale = new Vector2( Math.Clamp( Scale.x, -scale, scale ), Math.Clamp( Scale.y, -scale, scale ) ),
			Offset = new Vector2( Math.Clamp( Offset.x, -1f, 1f ), Math.Clamp( Offset.y, -1f, 1f ) ),
			Scroll = new Vector2( Math.Clamp( Scroll.x, -ranges.MaxScroll, ranges.MaxScroll ), Math.Clamp( Scroll.y, -ranges.MaxScroll, ranges.MaxScroll ) ),
			Gloss = Math.Clamp( Gloss, 0f, ranges.MaxGloss ),
			UseMetalness = UseMetalness,
			Metalness = UseMetalness ? Math.Clamp( Metalness, 0f, 1f ) : 0f,
			NormalStrength = Math.Clamp( NormalStrength, 0f, 1f ),
			Glow = Math.Clamp( Glow, 0f, ranges.MaxGlow ),
			GlowColor = SurfaceText.Unit( GlowColor ),
			Opacity = Math.Clamp( Opacity, ranges.MinOpacity, 1f )
		};
	}
}

/// <summary>
/// The widest values accepted. The host fills this from its policy.
/// </summary>
public sealed class SurfaceRanges
{
	public float MaxBrightness { get; set; } = 4f;
	public float MaxScale { get; set; } = 32f;
	public float MaxScroll { get; set; } = 4f;
	public float MaxGloss { get; set; } = 8f;
	public float MaxGlow { get; set; } = 6f;
	public float MinOpacity { get; set; } = 0.1f;

	/// <summary>What no machine draws beyond, whatever a host allows.</summary>
	public static SurfaceRanges Hard() => new SurfaceRanges
	{
		MaxBrightness = 16f,
		MaxScale = 128f,
		MaxScroll = 16f,
		MaxGloss = 32f,
		MaxGlow = 12f,
		MinOpacity = 0.05f
	};
}
