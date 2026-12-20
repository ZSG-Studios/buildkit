/// <summary>
/// A player's saved blueprints: named files in folders under <c>blueprint/</c> in <c>FileSystem.Data</c>,
/// on their own machine. Folders are written with '/' between names, "" being the top. Names are cleaned
/// so a file can never leave the library. Every change returns null, or a refusal reason code.
/// </summary>
public sealed class BlueprintLibrary
{
	/// <summary>
	/// The extension of a blueprint file.
	/// </summary>
	public const string Extension = ".json";

	/// <summary>
	/// The longest file or folder name.
	/// </summary>
	public const int MaxNameLength = 64;

	/// <summary>
	/// The deepest folder nesting.
	/// </summary>
	public const int MaxDepth = 8;

	/// <summary>
	/// The library's folder in <c>FileSystem.Data</c>.
	/// </summary>
	public string Root { get; private set; }

	/// <summary>
	/// The library under <paramref name="root"/> (a data folder path), "blueprint" by default.
	/// </summary>
	public BlueprintLibrary( string root = "blueprint" )
	{
		Root = string.IsNullOrWhiteSpace( root ) ? "blueprint" : root.Trim( '/' );
	}

	/// <summary>
	/// <paramref name="name"/> made safe for a file or folder name: letters, digits, spaces, '-', '_',
	/// '(' and ')' only, trimmed, at most <see cref="MaxNameLength"/> long. Null when nothing is left.
	/// </summary>
	public static string CleanName( string name )
	{
		if ( string.IsNullOrWhiteSpace( name ) ) return null;

		var builder = new System.Text.StringBuilder();
		foreach ( var c in name )
		{
			if ( char.IsLetterOrDigit( c ) || c == ' ' || c == '-' || c == '_' || c == '(' || c == ')' ) builder.Append( c );
		}

		var clean = builder.ToString().Trim();
		if ( clean.Length > MaxNameLength ) clean = clean.Substring( 0, MaxNameLength ).Trim();
		return clean.Length == 0 ? null : clean;
	}

	/// <summary>
	/// <paramref name="folder"/> with every part cleaned, or null when a part can't be cleaned or it is
	/// nested too deep. Empty for the top of the library.
	/// </summary>
	public static string CleanFolder( string folder )
	{
		if ( string.IsNullOrWhiteSpace( folder ) ) return "";

		var parts = folder.Split( '/', '\\' ).Where( x => !string.IsNullOrWhiteSpace( x ) ).ToList();
		if ( parts.Count > MaxDepth ) return null;

		var clean = new List<string>();
		foreach ( var part in parts )
		{
			var name = CleanName( part );
			if ( name is null || name != part.Trim() ) return null;
			clean.Add( name );
		}

		return string.Join( "/", clean );
	}

	/// <summary>
	/// The parent of <paramref name="folder"/>, "" for a top-level folder or the top itself.
	/// </summary>
	public static string Parent( string folder )
	{
		var clean = CleanFolder( folder ) ?? "";
		var slash = clean.LastIndexOf( '/' );
		return slash < 0 ? "" : clean.Substring( 0, slash );
	}

	/// <summary>
	/// <paramref name="name"/> inside <paramref name="folder"/>.
	/// </summary>
	public static string Join( string folder, string name ) => string.IsNullOrEmpty( folder ) ? name : folder + "/" + name;

	string FolderPath( string folder ) => string.IsNullOrEmpty( folder ) ? Root : Root + "/" + folder;

	string FilePath( string folder, string name ) => FolderPath( folder ) + "/" + name + Extension;

	/// <summary>
	/// The folders directly inside <paramref name="folder"/>, sorted.
	/// </summary>
	public List<string> Folders( string folder = "" )
	{
		var clean = CleanFolder( folder );
		if ( clean is null || !FileSystem.Data.DirectoryExists( FolderPath( clean ) ) ) return new List<string>();

		return FileSystem.Data.FindDirectory( FolderPath( clean ) )
			.Select( x => x.Trim( '/' ) )
			.Where( x => CleanName( x ) == x )
			.OrderBy( x => x, StringComparer.OrdinalIgnoreCase )
			.ToList();
	}

	/// <summary>
	/// The blueprint names (without extension) directly inside <paramref name="folder"/>, sorted.
	/// </summary>
	public List<string> Blueprints( string folder = "" )
	{
		var clean = CleanFolder( folder );
		if ( clean is null || !FileSystem.Data.DirectoryExists( FolderPath( clean ) ) ) return new List<string>();

		return FileSystem.Data.FindFile( FolderPath( clean ), "*" + Extension )
			.Select( x => x.Substring( 0, x.Length - Extension.Length ) )
			.Where( x => CleanName( x ) == x )
			.OrderBy( x => x, StringComparer.OrdinalIgnoreCase )
			.ToList();
	}

	/// <summary>
	/// True when <paramref name="folder"/> holds a blueprint called <paramref name="name"/>.
	/// </summary>
	public bool Exists( string folder, string name )
	{
		var cleanFolder = CleanFolder( folder );
		var cleanName = CleanName( name );
		return cleanFolder is not null && cleanName is not null && FileSystem.Data.FileExists( FilePath( cleanFolder, cleanName ) );
	}

	/// <summary>
	/// Saves blueprint JSON as <paramref name="name"/> in <paramref name="folder"/>, creating the folder.
	/// Refuses anything that isn't a blueprint, and an existing name unless <paramref name="overwrite"/>.
	/// </summary>
	public string Save( string folder, string name, string text, bool overwrite = false )
	{
		var cleanFolder = CleanFolder( folder );
		var cleanName = CleanName( name );
		if ( cleanFolder is null || cleanName is null ) return "blueprint.refuse.bad_name";
		if ( BlueprintData.Read( text ) is null ) return "blueprint.refuse.bad_file";
		if ( !overwrite && FileSystem.Data.FileExists( FilePath( cleanFolder, cleanName ) ) ) return "blueprint.refuse.exists";

		FileSystem.Data.CreateDirectory( FolderPath( cleanFolder ) );
		FileSystem.Data.WriteAllText( FilePath( cleanFolder, cleanName ), text );
		return null;
	}

	/// <summary>
	/// The JSON of blueprint <paramref name="name"/> in <paramref name="folder"/>, or null.
	/// </summary>
	public string Load( string folder, string name )
	{
		if ( !Exists( folder, name ) ) return null;

		return FileSystem.Data.ReadAllText( FilePath( CleanFolder( folder ), CleanName( name ) ) );
	}

	/// <summary>
	/// Lists only local Duplicator files dropped into the library root.
	/// </summary>
	public List<string> ImportFiles()
	{
		if ( !FileSystem.Data.DirectoryExists( Root ) ) FileSystem.Data.CreateDirectory( Root );
		return FileSystem.Data.FindFile( Root, "*" )
			.Where( x => x.EndsWith( ".dup", StringComparison.OrdinalIgnoreCase ) &&
				!x.Contains( "/" ) && !x.Contains( "\\" ) && !x.Contains( ":" ) )
			.OrderBy( x => x, StringComparer.OrdinalIgnoreCase ).ToList();
	}

	/// <summary>
	/// Copies a listed .dup into the current folder, retaining the original and refusing collisions.
	/// </summary>
	public string Import( string folder, string file, int maxChars )
	{
		if ( !ImportFiles().Contains( file ) ) return "blueprint.refuse.missing";
		var name = CleanName( file.Substring( 0, file.Length - 4 ) );
		if ( name is null || CleanFolder( folder ) is null ) return "blueprint.refuse.bad_name";
		var path = Root + "/" + file;
		if ( FileSystem.Data.FileSize( path ) > 4L * maxChars + 4 ) return "blueprint.refuse.too_big";
		var text = FileSystem.Data.ReadAllText( path );
		if ( text is null ) return "blueprint.refuse.missing";
		if ( text.Length > maxChars ) return "blueprint.refuse.too_big";
		var data = BlueprintData.Read( text );
		if ( data is null || data.Count == 0 ) return "blueprint.refuse.bad_file";
		foreach ( var root in data.Objects )
			if ( root is not System.Text.Json.Nodes.JsonObject ) return "blueprint.refuse.bad_file";
		return WriteNew( CleanFolder( folder ), name, text );
	}

	string WriteNew( string folder, string name, string text )
	{
		if ( Exists( folder, name ) ) return "blueprint.refuse.exists";
		FileSystem.Data.CreateDirectory( FolderPath( folder ) );
		FileSystem.Data.WriteAllText( FilePath( folder, name ), text );
		return null;
	}

	/// <summary>
	/// Moves an existing file without replacing another save. Verify the copy before removing the source.
	/// </summary>
	public string Move( string folder, string name, string destination )
	{
		var target = CleanFolder( destination );
		var clean = CleanName( name );
		if ( target is null || clean is null || CleanFolder( folder ) is null ) return "blueprint.refuse.bad_name";
		var text = Load( folder, clean );
		if ( text is null ) return "blueprint.refuse.missing";
		if ( target == CleanFolder( folder ) ) return null;
		var reason = WriteNew( target, clean, text );
		if ( reason is not null ) return reason;
		if ( Load( target, clean ) != text ) return "blueprint.refuse.bad_file";
		return Delete( folder, clean );
	}

	/// <summary>
	/// Renames a blueprint within its folder.
	/// </summary>
	public string Rename( string folder, string name, string newName )
	{
		var cleanFolder = CleanFolder( folder );
		var cleanNew = CleanName( newName );
		if ( cleanFolder is null || cleanNew is null ) return "blueprint.refuse.bad_name";
		if ( !Exists( cleanFolder, name ) ) return "blueprint.refuse.missing";

		var cleanOld = CleanName( name );
		if ( cleanOld == cleanNew ) return null;
		if ( FileSystem.Data.FileExists( FilePath( cleanFolder, cleanNew ) ) ) return "blueprint.refuse.exists";

		FileSystem.Data.WriteAllText( FilePath( cleanFolder, cleanNew ), FileSystem.Data.ReadAllText( FilePath( cleanFolder, cleanOld ) ) );
		FileSystem.Data.DeleteFile( FilePath( cleanFolder, cleanOld ) );
		return null;
	}

	/// <summary>
	/// Deletes a blueprint file.
	/// </summary>
	public string Delete( string folder, string name )
	{
		if ( !Exists( folder, name ) ) return "blueprint.refuse.missing";

		FileSystem.Data.DeleteFile( FilePath( CleanFolder( folder ), CleanName( name ) ) );
		return null;
	}

	/// <summary>
	/// Creates folder <paramref name="name"/> inside <paramref name="folder"/>.
	/// </summary>
	public string CreateFolder( string folder, string name )
	{
		var cleanParent = CleanFolder( folder );
		var cleanName = CleanName( name );
		if ( cleanParent is null || cleanName is null ) return "blueprint.refuse.bad_name";

		var path = Join( cleanParent, cleanName );
		if ( CleanFolder( path ) is null ) return "blueprint.refuse.bad_name";
		if ( FileSystem.Data.DirectoryExists( FolderPath( path ) ) ) return "blueprint.refuse.exists";

		FileSystem.Data.CreateDirectory( FolderPath( path ) );
		return null;
	}

	/// <summary>
	/// Deletes <paramref name="folder"/> if it is empty. Folders with anything in them are refused,
	/// so a slip can't take a whole collection with it.
	/// </summary>
	public string DeleteFolder( string folder )
	{
		var clean = CleanFolder( folder );
		if ( string.IsNullOrEmpty( clean ) ) return "blueprint.refuse.bad_name";
		if ( !FileSystem.Data.DirectoryExists( FolderPath( clean ) ) ) return "blueprint.refuse.missing";

		var path = FolderPath( clean );
		if ( FileSystem.Data.FindFile( path, "*" ).Any() || FileSystem.Data.FindDirectory( path ).Any() ) return "blueprint.refuse.not_empty";

		FileSystem.Data.DeleteDirectory( path );
		return null;
	}
}
