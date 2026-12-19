/// <summary>
/// A chip's main source plus the files it includes, as one string for uploads and downloads:
/// a header line "chip1 N", then for each of the N files "path\nlength\n" and its text, then
/// the main source. Uploads are length-checked by the host before unpacking.
/// </summary>
public sealed class CircuitChipBundle
{
	const string Magic = "chip1";

	/// <summary>
	/// The chip's own source.
	/// </summary>
	public string Source { get; set; } = "";

	/// <summary>
	/// The included files, by include path.
	/// </summary>
	public Dictionary<string, string> Includes { get; set; } = new( StringComparer.Ordinal );

	/// <summary>
	/// Every character in the bundle: the source and all includes, paths included.
	/// </summary>
	public int Length => (Source?.Length ?? 0) + Includes.Sum( x => x.Key.Length + (x.Value?.Length ?? 0) );

	/// <summary>
	/// The bundle as one string.
	/// </summary>
	public string Pack()
	{
		var text = new System.Text.StringBuilder();
		text.Append( Magic ).Append( ' ' ).Append( Includes.Count ).Append( '\n' );
		foreach ( var include in Includes )
		{
			var body = include.Value ?? "";
			text.Append( include.Key.Replace( '\n', ' ' ) ).Append( '\n' ).Append( body.Length ).Append( '\n' ).Append( body );
		}

		text.Append( Source ?? "" );
		return text.ToString();
	}

	/// <summary>
	/// Reads a packed bundle, or null when it is malformed or has more than
	/// <paramref name="maxIncludes"/> includes. Text without the header is taken as a bare source.
	/// </summary>
	public static CircuitChipBundle Unpack( string packed, int maxIncludes = 64 )
	{
		packed ??= "";
		if ( !packed.StartsWith( Magic + " ", StringComparison.Ordinal ) ) return new CircuitChipBundle { Source = packed };

		var bundle = new CircuitChipBundle();
		var at = packed.IndexOf( '\n' );
		if ( at < 0 || !int.TryParse( packed.Substring( Magic.Length + 1, at - Magic.Length - 1 ), out var count ) ) return null;
		if ( count < 0 || count > maxIncludes ) return null;

		at++;
		for ( var i = 0; i < count; i++ )
		{
			var pathEnd = packed.IndexOf( '\n', at );
			if ( pathEnd < 0 ) return null;
			var path = packed.Substring( at, pathEnd - at );

			var lengthEnd = packed.IndexOf( '\n', pathEnd + 1 );
			if ( lengthEnd < 0 || !int.TryParse( packed.Substring( pathEnd + 1, lengthEnd - pathEnd - 1 ), out var length ) ) return null;
			if ( length < 0 || lengthEnd + 1 + length > packed.Length ) return null;

			bundle.Includes[path] = packed.Substring( lengthEnd + 1, length );
			at = lengthEnd + 1 + length;
		}

		bundle.Source = packed.Substring( at );
		return bundle;
	}

	/// <summary>
	/// The include paths <paramref name="source"/> names with #include, in order, without repeats.
	/// </summary>
	public static List<string> IncludesOf( string source )
	{
		return CircuitChipLexer.Lex( source ).Tokens
			.Where( x => x.Kind == CircuitChipTokenKind.Include && x.Value.Length > 0 )
			.Select( x => x.Value )
			.Distinct()
			.ToList();
	}

	/// <summary>
	/// A bundle for <paramref name="source"/> whose includes (and theirs, up to
	/// <paramref name="maxFiles"/> files) are read through <paramref name="read"/>, which returns
	/// null for a missing file. Missing files are left out, so the host reports them.
	/// </summary>
	public static CircuitChipBundle Gather( string source, System.Func<string, string> read, int maxFiles = 16 )
	{
		var bundle = new CircuitChipBundle { Source = source ?? "" };
		var pending = new Queue<string>();
		foreach ( var first in IncludesOf( bundle.Source ) ) pending.Enqueue( first );

		while ( pending.Count > 0 && bundle.Includes.Count < maxFiles )
		{
			var path = pending.Dequeue();
			if ( bundle.Includes.ContainsKey( path ) ) continue;

			var text = read?.Invoke( path );
			if ( text is null ) continue;

			bundle.Includes[path] = text;
			foreach ( var next in IncludesOf( text ) ) pending.Enqueue( next );
		}

		return bundle;
	}
}
