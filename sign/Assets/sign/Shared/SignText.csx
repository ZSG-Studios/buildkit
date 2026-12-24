/// <summary>
/// Fills in placeholders: {players}, {maxplayers}, {time}, {owner}, {server}, {map} and {number}, and {web} with the Sandbox Extender.
/// Anything else in braces is shown as written.
/// </summary>
public static class SignText
{
	public static string Resolve( string text, SignContext context )
	{
		if ( string.IsNullOrEmpty( text ) || context is null || !text.Contains( '{' ) ) return text ?? "";

		// Split, so neither the fetched text nor a player's name can expand into the other.
		if ( context.Web is not null && text.Contains( "{web}" ) )
			return string.Join( context.Web, text.Split( "{web}" ).Select( part => Resolve( part, context ) ) );

		var result = text;
		result = result.Replace( "{players}", context.Players.ToString() );
		result = result.Replace( "{maxplayers}", context.MaxPlayers.ToString() );
		result = result.Replace( "{time}", Clock( context.ClockSeconds ) );
		result = result.Replace( "{number}", context.Number.ToString( "0.##", System.Globalization.CultureInfo.InvariantCulture ) );
		result = result.Replace( "{server}", context.Server ?? "" );
		result = result.Replace( "{map}", context.Map ?? "" );
		// Last, so a player's name can't expand into another placeholder.
		result = result.Replace( "{owner}", context.Owner ?? "" );
		return result;
	}

	/// <summary>Cuts filled-in text to <paramref name="limit"/>, never past the hard cap.</summary>
	public static string Cut( string text, int limit )
	{
		var max = limit > 0 ? Math.Min( limit, SignDesign.HardMaxChars ) : SignDesign.HardMaxChars;
		return text is null || text.Length <= max ? text ?? "" : text.Substring( 0, max );
	}

	/// <summary>Seconds of the day as hours and minutes.</summary>
	public static string Clock( int seconds )
	{
		var day = ((seconds % 86400) + 86400) % 86400;
		return $"{day / 3600:00}:{day / 60 % 60:00}";
	}
}
