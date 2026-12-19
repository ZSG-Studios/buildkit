/// <summary>
/// A player's saved chip programs: text files under <c>circuit/chips/</c> in <c>FileSystem.Data</c>,
/// on their own machine. A file is named by its path, folders separated by '/', without the
/// extension ("counter", "lib/math"); #include uses the same paths. Paths are cleaned so a file
/// can never leave the library. Every change returns null, or a refusal phrase key.
/// </summary>
public sealed class CircuitChipFiles
{
	/// <summary>
	/// The extension of a chip file.
	/// </summary>
	public const string Extension = ".txt";

	/// <summary>
	/// The longest file or folder name.
	/// </summary>
	public const int MaxNameLength = 64;

	/// <summary>
	/// The deepest folder nesting.
	/// </summary>
	public const int MaxDepth = 8;

	/// <summary>
	/// The most files <see cref="List"/> gives.
	/// </summary>
	public const int MaxListed = 500;

	/// <summary>
	/// The library's folder in <c>FileSystem.Data</c>.
	/// </summary>
	public string Root { get; set; }

	/// <summary>
	/// The library under <paramref name="root"/> (a data folder path), "circuit/chips" by default.
	/// </summary>
	public CircuitChipFiles( string root = "circuit/chips" )
	{
		Root = string.IsNullOrWhiteSpace( root ) ? "circuit/chips" : root.Trim( '/' );
	}

	/// <summary>
	/// <paramref name="path"/> made safe: each part letters, digits, spaces, '-' and '_' only,
	/// trimmed and at most <see cref="MaxNameLength"/> long, at most <see cref="MaxDepth"/> folders
	/// deep. Null when a part is empty or changes when cleaned (so "..", "a\\b" or "x:y" are refused).
	/// </summary>
	public static string CleanPath( string path )
	{
		if ( string.IsNullOrWhiteSpace( path ) ) return null;

		var parts = path.Trim().Split( '/' );
		if ( parts.Length > MaxDepth + 1 ) return null;

		foreach ( var part in parts )
		{
			if ( part.Length == 0 || part.Length > MaxNameLength || part.Trim() != part ) return null;

			foreach ( var c in part )
			{
				if ( !char.IsLetterOrDigit( c ) && c != ' ' && c != '-' && c != '_' ) return null;
			}
		}

		return string.Join( "/", parts );
	}

	string FilePath( string clean ) => Root + "/" + clean + Extension;

	/// <summary>
	/// Every chip file in the library (paths without extension), sorted, at most <see cref="MaxListed"/>.
	/// </summary>
	public List<string> List()
	{
		var found = new List<string>();
		if ( FileSystem.Data.DirectoryExists( Root ) ) Collect( "", 0, found );

		return found.OrderBy( x => x, StringComparer.OrdinalIgnoreCase ).ToList();
	}

	void Collect( string folder, int depth, List<string> found )
	{
		var path = folder.Length == 0 ? Root : Root + "/" + folder;

		foreach ( var file in FileSystem.Data.FindFile( path, "*" + Extension ) )
		{
			if ( found.Count >= MaxListed ) return;

			var name = file.Substring( 0, file.Length - Extension.Length );
			var full = folder.Length == 0 ? name : folder + "/" + name;
			if ( CleanPath( full ) == full ) found.Add( full );
		}

		if ( depth >= MaxDepth ) return;

		foreach ( var sub in FileSystem.Data.FindDirectory( path ) )
		{
			var name = sub.Trim( '/' );
			var full = folder.Length == 0 ? name : folder + "/" + name;
			if ( CleanPath( full ) == full ) Collect( full, depth + 1, found );
		}
	}

	/// <summary>
	/// True when the library has a file at <paramref name="path"/>.
	/// </summary>
	public bool Exists( string path )
	{
		var clean = CleanPath( path );
		return clean is not null && FileSystem.Data.FileExists( FilePath( clean ) );
	}

	/// <summary>
	/// The text of the file at <paramref name="path"/>, or null.
	/// </summary>
	public string Load( string path )
	{
		if ( !Exists( path ) ) return null;
		return FileSystem.Data.ReadAllText( FilePath( CleanPath( path ) ) );
	}

	/// <summary>
	/// Saves <paramref name="text"/> at <paramref name="path"/>, creating its folders and replacing
	/// what was there. Refuses bad paths and text longer than <paramref name="maxChars"/>.
	/// </summary>
	public string Save( string path, string text, int maxChars )
	{
		var clean = CleanPath( path );
		if ( clean is null ) return "circuit.chip.refuse.bad_name";
		if ( (text ?? "").Length > maxChars ) return "circuit.chip.refuse.too_big";

		var slash = clean.LastIndexOf( '/' );
		FileSystem.Data.CreateDirectory( slash < 0 ? Root : Root + "/" + clean.Substring( 0, slash ) );
		FileSystem.Data.WriteAllText( FilePath( clean ), text ?? "" );
		return null;
	}

	/// <summary>
	/// Deletes the file at <paramref name="path"/>.
	/// </summary>
	public string Delete( string path )
	{
		if ( !Exists( path ) ) return "circuit.chip.refuse.missing";

		FileSystem.Data.DeleteFile( FilePath( CleanPath( path ) ) );
		return null;
	}
}
