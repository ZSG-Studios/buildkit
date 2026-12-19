/// <summary>
/// A problem the Chip compiler (or the runtime) found: which file, where, and what. Line and
/// column are 1-based; 0 means "the whole file". Compiler messages are English, like the
/// language's keywords, and travel to the editor as text (see <see cref="Pack"/>).
/// </summary>
public sealed class CircuitChipDiagnostic
{
	/// <summary>
	/// The include path the problem is in, or "" for the chip's own source.
	/// </summary>
	public string File { get; set; } = "";

	/// <summary>
	/// The 1-based line, or 0.
	/// </summary>
	public int Line { get; set; }

	/// <summary>
	/// The 1-based column, or 0.
	/// </summary>
	public int Column { get; set; }

	/// <summary>
	/// What is wrong.
	/// </summary>
	public string Message { get; set; } = "";

	/// <summary>
	/// A diagnostic at a place.
	/// </summary>
	public static CircuitChipDiagnostic At( string file, int line, int column, string message )
	{
		return new CircuitChipDiagnostic { File = file ?? "", Line = line, Column = column, Message = message ?? "" };
	}

	/// <summary>
	/// "file: line 3, column 7: message", without the file for the chip's own source.
	/// </summary>
	public override string ToString()
	{
		var where = Line > 0 ? $"line {Line}, column {Column}: " : "";
		return (File.Length > 0 ? File + ": " : "") + where + Message;
	}

	/// <summary>
	/// Packs diagnostics into one string for an RPC: one per line, fields separated by tabs.
	/// </summary>
	public static string Pack( IEnumerable<CircuitChipDiagnostic> diagnostics )
	{
		if ( diagnostics is null ) return "";

		return string.Join( "\n", diagnostics.Where( x => x is not null )
			.Select( x => $"{Clean( x.File )}\t{x.Line}\t{x.Column}\t{Clean( x.Message )}" ) );
	}

	/// <summary>
	/// Reads diagnostics packed by <see cref="Pack"/>. Malformed lines are skipped, and at most
	/// <paramref name="max"/> are read.
	/// </summary>
	public static List<CircuitChipDiagnostic> Unpack( string packed, int max = 100 )
	{
		var list = new List<CircuitChipDiagnostic>();
		if ( string.IsNullOrEmpty( packed ) ) return list;

		foreach ( var line in packed.Split( '\n' ) )
		{
			if ( list.Count >= max ) break;

			var parts = line.Split( '\t' );
			if ( parts.Length != 4 ) continue;
			if ( !int.TryParse( parts[1], out var row ) || !int.TryParse( parts[2], out var column ) ) continue;

			list.Add( At( parts[0], Math.Max( 0, row ), Math.Max( 0, column ), parts[3] ) );
		}

		return list;
	}

	static string Clean( string text )
	{
		text ??= "";
		text = text.Replace( '\t', ' ' ).Replace( '\n', ' ' ).Replace( '\r', ' ' );
		return text.Length > 300 ? text.Substring( 0, 300 ) : text;
	}
}
