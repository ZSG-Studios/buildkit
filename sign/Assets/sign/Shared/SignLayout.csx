/// <summary>Pure maths: how big a screen is and where it goes on a surface.</summary>
public static class SignLayout
{
	/// <summary>Half the depth of a screen's collider.</summary>
	public const float HalfDepth = 0.25f;
	/// <summary>How far a screen's centre stands off the surface it is placed on.</summary>
	public const float SurfaceGap = 0.4f;
	/// <summary>Average glyph width as a share of the text size.</summary>
	public const float GlyphWidth = 0.55f;
	public const float BoldGlyphWidth = 0.62f;
	public const float LineHeight = 1.25f;

	// With the Extender a screen keeps room for the fetched text, as it arrives after the screen is sized.
	static int Characters( string text )
		=> text.Contains( "{web}" ) && SignWeb.Available() ? text.Length + SignWeb.Chars - 5 : text.Length;

	/// <summary>Width of one line of text, in world units before scale.</summary>
	public static float LineWidth( SignLine line )
		=> Characters( line.Text ) * line.Size * (line.Bold ? BoldGlyphWidth : GlyphWidth);

	/// <summary>
	/// The screen's width (x) and height (y) in world units, scale included. An estimate that is the
	/// same on every machine, so the collider matches without measuring rendered text.
	/// </summary>
	public static Vector2 Size( SignDesign design )
	{
		var width = 0f;
		var height = 0f;
		foreach ( var line in design.Lines )
		{
			// A scrolling line runs inside the width the other lines set.
			if ( line.Effect != SignEffect.Scroll ) width = MathF.Max( width, LineWidth( line ) );
			height += line.Size * LineHeight;
		}
		foreach ( var line in design.Lines )
			if ( line.Effect == SignEffect.Scroll && width <= 0f ) width = MathF.Min( LineWidth( line ), line.Size * 12f );

		var edge = (design.Padding + design.Border) * 2f;
		return new Vector2( MathF.Max( width + edge, 4f ), MathF.Max( height + edge, 2f ) ) * design.Scale;
	}

	/// <summary>
	/// The pose of a screen on a surface: forward is the surface normal (toward the reader), up is
	/// world up on walls and follows the player's view on floors and ceilings.
	/// </summary>
	public static Transform Pose( Vector3 point, Vector3 normal, Vector3 viewForward )
	{
		normal = normal.Normal;
		var up = Vector3.Up;
		if ( MathF.Abs( normal.z ) > 0.9f )
		{
			var flat = viewForward.WithZ( 0f ).Normal;
			if ( flat.LengthSquared < 0.01f ) flat = Vector3.Forward;
			up = normal.z > 0f ? flat : -flat;
		}
		return new Transform( point + normal * SurfaceGap, Rotation.LookAt( normal, up ) );
	}
}
