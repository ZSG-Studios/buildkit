using System.Globalization;
using System.Text.Json.Nodes;

/// <summary>
/// The text form of Surface's values. Numbers use the invariant culture and rounding, so the same
/// settings give the same text on every machine.
/// </summary>
public static class SurfaceText
{
	public static string Number( float value ) => MathF.Round( value, 4 ).ToString( CultureInfo.InvariantCulture );

	public static string Vector( Vector2 value ) => $"{Number( value.x )},{Number( value.y )}";

	public static string Color( Color value ) => $"{Number( value.r )},{Number( value.g )},{Number( value.b )}";

	public static float ReadNumber( string text, float fallback )
		=> float.TryParse( text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value ) && float.IsFinite( value ) ? value : fallback;

	public static Vector2 ReadVector( string text, Vector2 fallback )
	{
		var parts = ( text ?? "" ).Split( ',' );
		if ( parts.Length != 2 ) return fallback;
		return new Vector2( ReadNumber( parts[0], fallback.x ), ReadNumber( parts[1], fallback.y ) );
	}

	public static Color ReadColor( string text, Color fallback )
	{
		var parts = ( text ?? "" ).Split( ',' );
		if ( parts.Length != 3 ) return fallback;
		return new Color( ReadNumber( parts[0], fallback.r ), ReadNumber( parts[1], fallback.g ), ReadNumber( parts[2], fallback.b ) );
	}

	/// <summary>An opaque colour with each channel finite and within 0 to 1.</summary>
	public static Color Unit( Color value ) => new Color( Channel( value.r ), Channel( value.g ), Channel( value.b ) );

	static float Channel( float value ) => float.IsFinite( value ) ? Math.Clamp( value, 0f, 1f ) : 1f;

	/// <summary>A resource path or package ident, or "" when it can't be one.</summary>
	public static string Path( string path )
	{
		if ( string.IsNullOrWhiteSpace( path ) || path.Length > SurfaceSettings.MaxPath ) return "";
		foreach ( var c in path )
			if ( char.IsControl( c ) || c == '"' || c == '\\' ) return "";
		return path.Trim();
	}

	/// <summary>A string value of <paramref name="node"/>, or "".</summary>
	public static string Get( JsonObject node, string key )
		=> node is not null && node.TryGetPropertyValue( key, out var value ) && value is JsonValue text && text.TryGetValue<string>( out var result ) ? result : "";

	public static JsonObject Parse( string text )
	{
		if ( string.IsNullOrEmpty( text ) ) return null;
		try { return JsonNode.Parse( text ) as JsonObject; }
		catch ( Exception ) { return null; }
	}
}
