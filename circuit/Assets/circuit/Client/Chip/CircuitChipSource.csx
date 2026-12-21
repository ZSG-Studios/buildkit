using Sandbox.UI;

/// <summary>The normal text editor retains its caret, clipboard and undo handling.</summary>
public sealed class CircuitChipSource : TextEntry
{
	readonly Dictionary<string, Panel> palette = new();
	readonly Dictionary<string, Styles> styles = new();

	public CircuitChipSource()
	{
		AddClass( "source" );
		Multiline = true;
		AllowEmojiReplace = false;
		Label.Tokenize = false;
		foreach ( var key in new[] { "dir", "kw", "var", "str", "num", "fn", "com", "op" } )
		{
			var swatch = AddChild<Panel>( "swatch" );
			swatch.AddClass( key );
			palette[key] = swatch;
			styles[key] = new Styles();
		}
	}

	public bool HasRange() => Label.SelectionStart != Label.SelectionEnd;

	public bool PaletteChanged()
	{
		var ink = palette["var"].ComputedStyle?.FontColor;
		return ink.HasValue && !ink.Value.Equals( styles["var"].FontColor );
	}

	public bool Highlight( CircuitChipLexResult lexed )
	{
		if ( Label.Text != Text || lexed is null ) return false;
		foreach ( var pair in palette )
		{
			var colour = pair.Value.ComputedStyle?.FontColor;
			if ( !colour.HasValue ) return false;
			styles[pair.Key].FontColor = colour.Value;
		}
		Label.ClearStyleSpans();
		var end = 0;
		foreach ( var token in lexed.Tokens )
		{
			if ( token.Length <= 0 || token.Start < end || token.Start + token.Length > Text.Length ) continue;
			end = token.Start + token.Length;
			if ( styles.TryGetValue( CircuitChipEditorText.ClassOf( token ), out var style ) )
				Label.SetStyleSpan( token.Start, end, style );
		}
		return true;
	}
}
