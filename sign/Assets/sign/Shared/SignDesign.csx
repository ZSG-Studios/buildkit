using System.Text.Json.Nodes;

/// <summary>
/// Everything a screen shows: its lines and the panel behind them. It travels and is saved as one
/// JSON string, so the tool setting, the placed screen, Sandbox duplication and presets all carry
/// the same thing. <see cref="Read"/> clamps every value, so a parsed design is always safe to draw.
/// </summary>
public sealed class SignDesign
{
	public const int MaxLines = 8;
	/// <summary>Hard cap on one line, whatever the host's policy says.</summary>
	public const int HardMaxChars = 256;
	/// <summary>Longest JSON string a screen or request may carry.</summary>
	public const int HardMaxJson = 24000;

	public const float MinSize = 1f, MaxSize = 64f;
	public const float MinScale = 0.1f, MaxScale = 8f;
	public const float MinViewDistance = 100f, MaxViewDistance = 10000f;
	public const float MaxPadding = 20f, MaxBorder = 4f;

	public List<SignLine> Lines { get; set; } = new();

	public bool Background { get; set; } = true;
	public Color BackgroundColor { get; set; } = Color.Black;
	public float Opacity { get; set; } = 0.6f;
	public float Padding { get; set; } = 2f;
	public float Border { get; set; } = 0.3f;
	public Color BorderColor { get; set; } = Color.White;
	public bool TwoSided { get; set; }
	public bool FaceViewer { get; set; }
	public float Scale { get; set; } = 1f;
	public float ViewDistance { get; set; } = 1500f;
	/// <summary>The address whose text {web} shows, used only with the Sandbox Extender.</summary>
	public string Web { get; set; } = "";

	/// <summary>The design a fresh tool starts with.</summary>
	public static SignDesign Default()
	{
		var design = new SignDesign();
		design.Lines.Add( new SignLine { Text = "Hello" } );
		return design;
	}

	/// <summary>Whether any line has something to show.</summary>
	public bool HasText() => Lines.Any( line => !string.IsNullOrWhiteSpace( line.Text ) );

	/// <summary>The longest line, in characters.</summary>
	public int LongestLine() => Lines.Count == 0 ? 0 : Lines.Max( line => line.Text.Length );

	/// <summary>Whether a line uses a placeholder such as <c>{time}</c>.</summary>
	public bool Uses( string token ) => Lines.Any( line => line.Text.Contains( token ) );

	/// <summary>Cuts and clamps every value in place.</summary>
	public SignDesign Clamp()
	{
		if ( Lines.Count > MaxLines ) Lines.RemoveRange( MaxLines, Lines.Count - MaxLines );
		foreach ( var line in Lines )
		{
			line.Text = CleanText( line.Text );
			line.Size = Range( line.Size, MinSize, MaxSize, 8f );
			line.Color = CleanColor( line.Color, Color.White );
			line.OutlineColor = CleanColor( line.OutlineColor, Color.Black );
			line.Font = CleanFont( line.Font );
			if ( (int)line.Align < 0 || (int)line.Align > (int)SignAlign.Right ) line.Align = SignAlign.Center;
			if ( (int)line.Effect < 0 || (int)line.Effect > (int)SignEffect.Scroll ) line.Effect = SignEffect.None;
		}
		BackgroundColor = CleanColor( BackgroundColor, Color.Black );
		BorderColor = CleanColor( BorderColor, Color.White );
		Opacity = Range( Opacity, 0f, 1f, 0.6f );
		Padding = Range( Padding, 0f, MaxPadding, 2f );
		Border = Range( Border, 0f, MaxBorder, 0.3f );
		Scale = Range( Scale, MinScale, MaxScale, 1f );
		ViewDistance = Range( ViewDistance, MinViewDistance, MaxViewDistance, 1500f );
		Web = CleanText( Web ).Trim();
		if ( Web.Length > SignWeb.MaxAddress ) Web = "";
		return this;
	}

	static float Range( float value, float min, float max, float fallback )
		=> float.IsFinite( value ) ? Math.Clamp( value, min, max ) : fallback;

	static Color CleanColor( Color color, Color fallback )
	{
		if ( !float.IsFinite( color.r ) || !float.IsFinite( color.g ) || !float.IsFinite( color.b ) || !float.IsFinite( color.a ) )
			return fallback;
		return new Color( Math.Clamp( color.r, 0f, 1f ), Math.Clamp( color.g, 0f, 1f ), Math.Clamp( color.b, 0f, 1f ), Math.Clamp( color.a, 0f, 1f ) );
	}

	/// <summary>One line of printable text, cut at <see cref="HardMaxChars"/>.</summary>
	public static string CleanText( string text )
	{
		if ( string.IsNullOrEmpty( text ) ) return "";
		var chars = text.Where( c => !char.IsControl( c ) ).Take( HardMaxChars ).ToArray();
		return new string( chars );
	}

	static string CleanFont( string font )
	{
		if ( string.IsNullOrWhiteSpace( font ) || font.Length > 64 ) return "Poppins";
		// The engine cannot find this family by name, so designs saved with it are drawn in Roboto.
		if ( font == "Roboto Condensed" ) return "Roboto";
		return font.All( c => char.IsLetterOrDigit( c ) || c == ' ' || c == '-' || c == '_' ) ? font : "Poppins";
	}

	/// <summary>The design as its saved JSON string.</summary>
	public string Write()
	{
		var lines = new JsonArray();
		foreach ( var line in Lines )
		{
			lines.Add( new JsonObject
			{
				["t"] = line.Text,
				["s"] = line.Size,
				["c"] = Pack( line.Color ),
				["f"] = line.Font,
				["b"] = line.Bold,
				["i"] = line.Italic,
				["o"] = line.Outline,
				["oc"] = Pack( line.OutlineColor ),
				["sh"] = line.Shadow,
				["a"] = (int)line.Align,
				["e"] = (int)line.Effect
			} );
		}

		return new JsonObject
		{
			["v"] = 1,
			["bg"] = Background,
			["bgc"] = Pack( BackgroundColor ),
			["op"] = Opacity,
			["pad"] = Padding,
			["bw"] = Border,
			["bc"] = Pack( BorderColor ),
			["two"] = TwoSided,
			["face"] = FaceViewer,
			["scale"] = Scale,
			["dist"] = ViewDistance,
			["web"] = Web,
			["lines"] = lines
		}.ToJsonString();
	}

	/// <summary>Parses and clamps a saved design, or returns null when the text isn't one.</summary>
	public static SignDesign Read( string json )
	{
		if ( string.IsNullOrEmpty( json ) || json.Length > HardMaxJson ) return null;

		try
		{
			if ( JsonNode.Parse( json ) is not JsonObject root || root["lines"] is not JsonArray lines ) return null;

			var design = new SignDesign
			{
				Background = Flag( root, "bg", true ),
				BackgroundColor = Unpack( root["bgc"], Color.Black ),
				Opacity = Number( root, "op", 0.6f ),
				Padding = Number( root, "pad", 2f ),
				Border = Number( root, "bw", 0.3f ),
				BorderColor = Unpack( root["bc"], Color.White ),
				TwoSided = Flag( root, "two", false ),
				FaceViewer = Flag( root, "face", false ),
				Scale = Number( root, "scale", 1f ),
				ViewDistance = Number( root, "dist", 1500f ),
				Web = root["web"] is JsonValue web ? web.GetValue<string>() : ""
			};

			foreach ( var node in lines )
			{
				if ( design.Lines.Count >= MaxLines ) break;
				if ( node is not JsonObject line ) continue;
				design.Lines.Add( new SignLine
				{
					Text = line["t"] is JsonValue text ? text.GetValue<string>() : "",
					Size = Number( line, "s", 8f ),
					Color = Unpack( line["c"], Color.White ),
					Font = line["f"] is JsonValue font ? font.GetValue<string>() : "Poppins",
					Bold = Flag( line, "b", false ),
					Italic = Flag( line, "i", false ),
					Outline = Flag( line, "o", true ),
					OutlineColor = Unpack( line["oc"], Color.Black ),
					Shadow = Flag( line, "sh", false ),
					Align = (SignAlign)(int)Number( line, "a", 1f ),
					Effect = (SignEffect)(int)Number( line, "e", 0f )
				} );
			}

			return design.Clamp();
		}
		catch ( Exception )
		{
			return null;
		}
	}

	static JsonArray Pack( Color color ) => new JsonArray { color.r, color.g, color.b, color.a };

	static Color Unpack( JsonNode node, Color fallback )
	{
		if ( node is not JsonArray parts || parts.Count != 4 ) return fallback;
		return new Color( Value( parts[0], fallback.r ), Value( parts[1], fallback.g ), Value( parts[2], fallback.b ), Value( parts[3], fallback.a ) );
	}

	static float Value( JsonNode node, float fallback )
	{
		if ( node is not JsonValue value ) return fallback;
		return float.TryParse( value.ToJsonString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number ) ? number : fallback;
	}

	static float Number( JsonObject node, string key, float fallback ) => Value( node[key], fallback );

	static bool Flag( JsonObject node, string key, bool fallback )
	{
		var text = node[key]?.ToJsonString();
		return text == "true" || (text != "false" && fallback);
	}
}
