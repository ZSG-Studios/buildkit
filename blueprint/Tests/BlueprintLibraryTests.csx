/// <summary>
/// The file library saves, lists, loads, renames and deletes blueprints in folders under its root in
/// FileSystem.Data.
/// </summary>
public static class BlueprintLibraryTests
{
	const string Root = "blueprint/__buildkit_tests__";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 3 );
		Clear();
		try
		{
			var origin = new Transform( world.Base );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { world.Prop( Vector3.Zero ) }, origin ), origin );

			var library = new BlueprintLibrary( Root );
			check.Equal( Root, library.Root, "the library keeps its root" );
			check.Equal( 0, library.Blueprints().Count, "a new library is empty" );
			check.Equal( 0, library.Folders().Count, "a new library has no folders" );

			check.Equal( null, library.Save( "", "car", text ), "a blueprint saves at the top" );
			check.True( library.Exists( "", "car" ), "it exists" );
			check.True( FileSystem.Data.FileExists( Root + "/car.json" ), "it is a .json file under the root" );
			check.Equal( text, library.Load( "", "car" ), "it loads back unchanged" );
			check.Equal( "blueprint.refuse.exists", library.Save( "", "car", text ), "saving over a name is refused" );
			check.Equal( null, library.Save( "", "car", text, overwrite: true ), "unless overwriting" );
			check.Equal( "blueprint.refuse.bad_file", library.Save( "", "junk", "not a blueprint" ), "non-blueprints are refused" );
			check.Equal( "blueprint.refuse.bad_name", library.Save( "", "..", text ), "an empty clean name is refused" );
			check.Equal( "blueprint.refuse.bad_name", library.Save( "../..", "x", text ), "an escaping folder is refused" );

			check.Equal( null, library.CreateFolder( "", "planes" ), "a folder is created" );
			check.Equal( "blueprint.refuse.exists", library.CreateFolder( "", "planes" ), "a folder name is only used once" );
			check.Equal( null, library.Save( "planes", "glider", text ), "a blueprint saves in a folder" );
			check.Equal( null, library.Save( "planes/jets", "fast", text ), "saving creates missing folders" );

			check.Equal( "car", string.Join( ",", library.Blueprints( "" ) ), "the top lists its blueprints" );
			check.Equal( "planes", string.Join( ",", library.Folders( "" ) ), "the top lists its folders" );
			check.Equal( "glider", string.Join( ",", library.Blueprints( "planes" ) ), "a folder lists its blueprints" );
			check.Equal( "jets", string.Join( ",", library.Folders( "planes" ) ), "a folder lists its folders" );
			check.Equal( 0, library.Blueprints( "nowhere" ).Count, "a missing folder lists nothing" );

			check.Equal( null, library.Rename( "planes", "glider", "Sailplane" ), "a blueprint renames" );
			check.True( !library.Exists( "planes", "glider" ) && library.Exists( "planes", "Sailplane" ), "only the new name exists" );
			check.Equal( text, library.Load( "planes", "Sailplane" ), "a renamed blueprint keeps its contents" );
			check.Equal( "blueprint.refuse.missing", library.Rename( "planes", "glider", "x" ), "renaming a missing file is refused" );
			library.Save( "planes", "other", text );
			check.Equal( "blueprint.refuse.exists", library.Rename( "planes", "other", "Sailplane" ), "renaming onto a name is refused" );
			check.Equal( "blueprint.refuse.bad_name", library.Rename( "planes", "other", "//" ), "renaming to nothing is refused" );

			check.Equal( "blueprint.refuse.not_empty", library.DeleteFolder( "planes" ), "a folder with files isn't deleted" );
			check.Equal( null, library.Delete( "planes/jets", "fast" ), "a blueprint deletes" );
			check.True( !library.Exists( "planes/jets", "fast" ), "it is gone" );
			check.Equal( "blueprint.refuse.missing", library.Delete( "planes/jets", "fast" ), "deleting it again is refused" );
			check.Equal( null, library.DeleteFolder( "planes/jets" ), "an empty folder deletes" );
			check.Equal( "blueprint.refuse.missing", library.DeleteFolder( "planes/jets" ), "deleting it again is refused" );
			check.Equal( "blueprint.refuse.bad_name", library.DeleteFolder( "" ), "the top can't be deleted" );
			check.Equal( null, library.Load( "", "nothing" ), "loading a missing blueprint gives null" );

			FileSystem.Data.WriteAllText( Root + "/plane.dup", text );
			FileSystem.Data.WriteAllText( Root + "/script.txt", text );
			check.Equal( "plane.dup", string.Join( ",", library.ImportFiles() ), "only .dup files are listed" );
			check.Equal( "blueprint.refuse.missing", library.Import( "", "script.txt", text.Length ), "other extensions are refused" );
			check.Equal( "blueprint.refuse.missing", library.Import( "", "../plane.dup", text.Length ), "import stays in the library" );
			FileSystem.Data.WriteAllText( Root + "/invalid.dup", "print(1)" );
			check.Equal( "blueprint.refuse.bad_file", library.Import( "", "invalid.dup", 100 ), "renamed script text is refused" );
			check.Equal( "blueprint.refuse.too_big", library.Import( "", "plane.dup", 1 ), "oversize import refused" );
			check.Equal( null, library.Import( "planes", "plane.dup", text.Length ), "import into a folder" );
			check.Equal( "blueprint.refuse.exists", library.Import( "planes", "plane.dup", text.Length ), "no overwrite" );
			check.Equal( null, library.Move( "planes", "plane", "planes/jets" ), "move to nested folder" );
			check.True( !library.Exists( "planes", "plane" ) && library.Load( "planes/jets", "plane" ) == text, "only the destination holds the moved save" );
			check.Equal( null, library.Import( "", "plane.dup", text.Length ), "original .dup remains available" );
			check.Equal( "blueprint.refuse.exists", library.Move( "", "plane", "planes/jets" ), "move refuses collision" );
			check.Equal( text, library.Load( "", "plane" ), "failed move retains the source" );
		}
		finally
		{
			Clear();
			world.Clean();
		}

		return check.Result();
	}

	static void Clear()
	{
		if ( FileSystem.Data.DirectoryExists( Root ) ) FileSystem.Data.DeleteDirectory( Root, true );
	}
}
