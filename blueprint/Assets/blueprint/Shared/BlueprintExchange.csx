/// <summary>
/// Moves blueprints between the library and Sandbox's own Duplicator saves (local storage entries of
/// type "dupe", which Sandbox can also publish to the Workshop). A blueprint file is a valid dupe and
/// the other way round, so nothing is converted. Saves are named by their storage id, because scripts
/// can't name the storage entry type. Every change returns null, or a refusal reason code.
/// </summary>
public static class BlueprintExchange
{
	/// <summary>
	/// The storage entry type Sandbox's Duplicator saves under.
	/// </summary>
	public const string DupeType = "dupe";

	/// <summary>
	/// The file inside a dupe entry that holds its JSON.
	/// </summary>
	public const string DupeFile = "/dupe.json";

	/// <summary>
	/// Sandbox's Duplicator saves on this machine, newest first.
	/// </summary>
	public static List<BlueprintDuplicatorSave> DuplicatorSaves()
	{
		var saves = new List<BlueprintDuplicatorSave>();
		foreach ( var entry in Storage.GetAll( DupeType ).OrderByDescending( x => x.Created ) )
		{
			var name = entry.GetMeta<string>( "name" );
			saves.Add( new BlueprintDuplicatorSave { Id = entry.Id.ToString(), Name = string.IsNullOrWhiteSpace( name ) ? entry.Id.ToString() : name } );
		}

		return saves;
	}

	/// <summary>
	/// Copies blueprint <paramref name="name"/> from <paramref name="folder"/> into Sandbox's Duplicator saves.
	/// <paramref name="id"/> is the new save's id, or null when refused.
	/// </summary>
	public static string Export( BlueprintLibrary library, string folder, string name, out string id )
	{
		id = null;
		var text = library.Load( folder, name );
		if ( text is null ) return "blueprint.refuse.missing";

		var data = BlueprintData.Read( text );
		if ( data is null ) return "blueprint.refuse.bad_file";

		var entry = Storage.CreateEntry( DupeType );
		entry.SetMeta( "name", BlueprintLibrary.CleanName( name ) );
		entry.SetMeta( "packages", data.Packages );
		entry.Files.WriteAllText( DupeFile, text );
		id = entry.Id.ToString();
		return null;
	}

	/// <summary>
	/// Saves the Duplicator save with id <paramref name="id"/> into <paramref name="folder"/> as
	/// <paramref name="name"/> (its own name when null).
	/// </summary>
	public static string Import( BlueprintLibrary library, string id, string folder, string name = null )
	{
		var text = ReadSave( id );
		if ( text is null ) return "blueprint.refuse.missing";

		var save = DuplicatorSaves().FirstOrDefault( x => x.Id == id );
		return library.Save( folder, name ?? save?.Name, text );
	}

	/// <summary>
	/// The JSON of the Duplicator save with id <paramref name="id"/>, or null.
	/// </summary>
	public static string ReadSave( string id )
	{
		foreach ( var entry in Storage.GetAll( DupeType ) )
		{
			if ( entry.Id.ToString() != id ) continue;
			return entry.Files.FileExists( DupeFile ) ? entry.Files.ReadAllText( DupeFile ) : null;
		}

		return null;
	}

	/// <summary>
	/// Deletes the Duplicator save with id <paramref name="id"/>. For tests and tidy-ups; the browser
	/// leaves Sandbox's saves alone.
	/// </summary>
	public static bool DeleteSave( string id )
	{
		foreach ( var entry in Storage.GetAll( DupeType ).ToList() )
		{
			if ( entry.Id.ToString() != id ) continue;
			entry.Delete();
			return true;
		}

		return false;
	}
}
