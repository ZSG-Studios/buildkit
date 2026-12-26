/// <summary>
/// What wires show on a screen in place of the owner's values. A null field is not wired. The owner's
/// design is never written, so it is back as soon as the wire is gone.
/// </summary>
public sealed class SignWired
{
	public const float MaxScrollRate = 4f;

	public string Text { get; set; }
	public float? Number { get; set; }
	public Color? Colour { get; set; }
	public bool? Shown { get; set; }
	public float? Size { get; set; }
	public float? Brightness { get; set; }
	public float? Scroll { get; set; }

	public bool Empty() => Text is null && Number is null && Colour is null && Shown is null && Size is null && Brightness is null && Scroll is null;

	public static bool Same( SignWired a, SignWired b )
		=> a is null || b is null ? a is null && b is null
			: a.Text == b.Text && a.Number == b.Number && SameColour( a.Colour, b.Colour ) && a.Shown == b.Shown
				&& a.Size == b.Size && a.Brightness == b.Brightness && a.Scroll == b.Scroll;

	// Scripts can't compare optional colours with ==.
	static bool SameColour( Color? a, Color? b ) => a.HasValue == b.HasValue && (!a.HasValue || a.Value.Equals( b.Value ));

	/// <summary>
	/// The owner's design with the wired text, colour, size and brightness, or null when none of those is
	/// wired. Each line of wired text is one line on the screen, styled as the owner's line at that place,
	/// or the last one, and cut to <paramref name="maxChars"/>. The caller still holds it to the size limits.
	/// </summary>
	public static SignDesign Apply( SignDesign owner, SignWired wired, int maxChars )
	{
		if ( owner is null || wired is null ) return null;
		if ( wired.Text is null && wired.Colour is null && wired.Size is null && wired.Brightness is null ) return null;

		var design = SignDesign.Read( owner.Write() );
		if ( design is null ) return null;

		if ( wired.Text is not null )
		{
			var styles = design.Lines.ToList();
			design.Lines.Clear();
			foreach ( var part in wired.Text.Replace( "\r", "" ).Split( '\n' ).Take( SignDesign.MaxLines ) )
			{
				var style = styles.Count == 0 ? new SignLine() : styles[Math.Min( design.Lines.Count, styles.Count - 1 )];
				var text = SignDesign.CleanText( part );
				if ( maxChars > 0 && text.Length > maxChars ) text = text.Substring( 0, maxChars );
				design.Lines.Add( new SignLine
				{
					Text = text, Size = style.Size, Color = style.Color, Font = style.Font, Bold = style.Bold, Italic = style.Italic,
					Outline = style.Outline, OutlineColor = style.OutlineColor, Shadow = style.Shadow, Align = style.Align, Effect = style.Effect
				} );
			}
		}

		if ( wired.Colour is { } colour )
			foreach ( var line in design.Lines ) line.Color = colour.WithAlpha( line.Color.a );
		if ( wired.Brightness is { } brightness )
		{
			foreach ( var line in design.Lines ) line.Color = Dim( line.Color, brightness );
			design.BorderColor = Dim( design.BorderColor, brightness );
		}
		if ( wired.Size is { } size ) design.Scale = size;

		return design.Clamp();
	}

	static Color Dim( Color colour, float brightness )
	{
		var b = float.IsFinite( brightness ) ? Math.Clamp( brightness, 0f, 1f ) : 1f;
		return new Color( colour.r * b, colour.g * b, colour.b * b, colour.a );
	}
}
