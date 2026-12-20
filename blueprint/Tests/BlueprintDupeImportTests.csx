/// <summary>Checks native import validation and exact payload preservation in an isolated library.</summary>
public static class BlueprintDupeImportTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var root = "__buildkit_dupe_import_qa_" + Guid.NewGuid().ToString( "N" );
		var library = new BlueprintLibrary( root );
		var world = new BlueprintTestWorld( 3 );
		const string folder = "Imported/Nested";
		const string malformed = "{\"Objects\":[42]}";
		const string brokenJson = "{\"Objects\":[";
		try
		{
			var origin = new Transform( world.Base );
			var prop = world.Prop( Vector3.Zero );
			var valid = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { prop }, origin ), origin );
			check.Equal( 1, BlueprintData.Read( valid )?.Count ?? 0, "a real duplication contributes one root object" );
			FileSystem.Data.CreateDirectory( root );
			FileSystem.Data.WriteAllText( root + "/BadRoot.dup", malformed );
			FileSystem.Data.WriteAllText( root + "/Broken.dup", brokenJson );
			FileSystem.Data.WriteAllText( root + "/Valid.dup", valid );
			check.Equal( "BadRoot.dup,Broken.dup,Valid.dup", string.Join( ",", library.ImportFiles() ), "all three inputs are listed" );

			check.Equal( "blueprint.refuse.bad_file", library.Import( folder, "BadRoot.dup", 100000 ), "a scalar object root is rejected" );
			check.Equal( "blueprint.refuse.bad_file", library.Import( folder, "Broken.dup", 100000 ), "invalid JSON is rejected" );
			check.True( !FileSystem.Data.DirectoryExists( root + "/Imported" ), "bad imports create no destination directory" );
			check.Equal( null, library.Import( folder, "Valid.dup", valid.Length ), "real duplication imports at the exact size limit" );
			check.Equal( "Valid", string.Join( ",", library.Blueprints( folder ) ), "only the valid file appears in the destination" );
			check.Equal( valid, library.Load( folder, "Valid" ), "import preserves the exact valid payload" );
			check.Equal( malformed, FileSystem.Data.ReadAllText( root + "/BadRoot.dup" ), "the malformed source is retained" );
			check.Equal( brokenJson, FileSystem.Data.ReadAllText( root + "/Broken.dup" ), "the broken JSON source is retained" );
			check.Equal( valid, FileSystem.Data.ReadAllText( root + "/Valid.dup" ), "the valid source is retained" );
		}
		finally
		{
			foreach ( var name in new[] { "BadRoot", "Broken", "Valid" } )
			{
				library.Delete( folder, name );
				var source = root + "/" + name + ".dup";
				if ( FileSystem.Data.FileExists( source ) ) FileSystem.Data.DeleteFile( source );
			}
			library.DeleteFolder( folder );
			library.DeleteFolder( "Imported" );
			if ( FileSystem.Data.DirectoryExists( root ) && !FileSystem.Data.FindFile( root, "*" ).Any()
				&& !FileSystem.Data.FindDirectory( root ).Any() ) FileSystem.Data.DeleteDirectory( root );
			world.Clean();
		}
		check.True( !FileSystem.Data.DirectoryExists( root ), "the isolated test library was removed" );
		return check.Result();
	}
}
