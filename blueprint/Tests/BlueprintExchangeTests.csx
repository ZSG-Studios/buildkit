/// <summary>
/// Blueprints export to Sandbox's Duplicator saves and import back from them unchanged.
/// </summary>
public static class BlueprintExchangeTests
{
	const string Root = "blueprint/__buildkit_exchange_tests__";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 7 );
		var library = new BlueprintLibrary( Root );
		string id = null;
		try
		{
			var origin = new Transform( world.Base );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { world.Prop( Vector3.Zero ) }, origin ), origin );
			library.Save( "", "exported", text );

			check.Equal( null, BlueprintExchange.Export( library, "", "exported", out id ), "a blueprint exports" );
			check.True( !string.IsNullOrEmpty( id ), "the export has an id" );
			check.Equal( text, BlueprintExchange.ReadSave( id ), "the Duplicator save holds the blueprint" );

			var listed = BlueprintExchange.DuplicatorSaves().FirstOrDefault( x => x.Id == id );
			check.True( listed is not null, "the save is listed" );
			check.Equal( "exported", listed?.Name, "the save shows the blueprint's name" );

			check.Equal( null, BlueprintExchange.Import( library, id, "imports" ), "the save imports" );
			check.Equal( text, library.Load( "imports", "exported" ), "the import is unchanged, under the save's name" );
			check.Equal( null, BlueprintExchange.Import( library, id, "imports", "renamed" ), "an import can take a new name" );
			check.True( library.Exists( "imports", "renamed" ), "the renamed import exists" );
			check.Equal( "blueprint.refuse.exists", BlueprintExchange.Import( library, id, "imports" ), "importing over a name is refused" );

			check.Equal( "blueprint.refuse.missing", BlueprintExchange.Export( library, "", "nothing", out _ ), "exporting a missing blueprint is refused" );
			check.Equal( "blueprint.refuse.missing", BlueprintExchange.Import( library, "0", "" ), "importing a missing save is refused" );
			check.Equal( null, BlueprintExchange.ReadSave( "0" ), "a missing save reads as null" );
		}
		finally
		{
			if ( id is not null ) BlueprintExchange.DeleteSave( id );
			if ( FileSystem.Data.DirectoryExists( Root ) ) FileSystem.Data.DeleteDirectory( Root, true );
			world.Clean();
		}

		check.True( id is null || BlueprintExchange.ReadSave( id ) is null, "the test save is removed" );
		return check.Result();
	}
}
