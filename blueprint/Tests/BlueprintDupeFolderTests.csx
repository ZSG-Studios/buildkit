/// <summary>Checks that folder changes preserve existing saves and native import sources.</summary>
public static class BlueprintDupeFolderTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var root = "__buildkit_dupe_qa_" + Guid.NewGuid().ToString( "N" );
		var library = new BlueprintLibrary( root );
		var world = new BlueprintTestWorld( 3 );
		try
		{
			var origin = new Transform( world.Base );
			var first = world.Prop( Vector3.Zero );
			var second = world.Prop( Vector3.Forward * 60f );
			var one = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { first }, origin ), origin );
			var two = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { first, second }, origin ), origin );
			check.True( one != two, "the folder fixtures have different payloads" );

			FileSystem.Data.CreateDirectory( root );
			FileSystem.Data.WriteAllText( root + "/Shared.json", two );
			FileSystem.Data.WriteAllText( root + "/Drop.dup", two );
			check.Equal( null, library.Save( "Left/Nested", "Shared", one ), "nested save succeeds" );
			check.Equal( null, library.Save( "Right", "Shared", two ), "same name in another folder is independent" );
			check.Equal( "Shared", string.Join( ",", library.Blueprints() ), "only root saves appear at the top" );
			check.Equal( "Nested", string.Join( ",", library.Folders( "Left" ) ), "only its direct child is listed" );
			check.Equal( "Shared", string.Join( ",", library.Blueprints( "Left/Nested" ) ), "the nested save appears in its own folder" );

			check.Equal( "blueprint.refuse.exists", library.Move( "Left/Nested", "Shared", "Right" ), "move refuses a destination collision" );
			check.Equal( one, library.Load( "Left/Nested", "Shared" ), "the refused move preserves its source" );
			check.Equal( two, library.Load( "Right", "Shared" ), "the refused move preserves the destination" );
			check.Equal( null, library.Move( "Left/Nested", "Shared", "Left" ), "move to an unused destination succeeds" );
			check.Equal( one, library.Load( "Left", "Shared" ), "the successful move preserves its payload" );
			check.True( !library.Exists( "Left/Nested", "Shared" ), "only the successful move removes its source" );

			check.Equal( null, library.Import( "Left", "Drop.dup", 100000 ), "native import copies into the requested folder" );
			check.Equal( "blueprint.refuse.exists", library.Import( "Left", "Drop.dup", 100000 ), "import refuses an existing destination" );
			check.Equal( two, library.Load( "Left", "Drop" ), "the imported payload survives the repeated import" );
			check.Equal( two, FileSystem.Data.ReadAllText( root + "/Drop.dup" ), "the original native file is unchanged" );
			check.Equal( two, library.Load( "", "Shared" ), "the existing root save is unchanged" );
			check.Equal( two, library.Load( "Right", "Shared" ), "the sibling save is unchanged" );
		}
		finally
		{
			library.Delete( "Left/Nested", "Shared" );
			library.Delete( "Left", "Shared" );
			library.Delete( "Left", "Drop" );
			library.Delete( "Right", "Shared" );
			library.Delete( "", "Shared" );
			library.DeleteFolder( "Left/Nested" );
			library.DeleteFolder( "Left" );
			library.DeleteFolder( "Right" );
			if ( FileSystem.Data.FileExists( root + "/Drop.dup" ) ) FileSystem.Data.DeleteFile( root + "/Drop.dup" );
			if ( FileSystem.Data.DirectoryExists( root ) && !FileSystem.Data.FindFile( root, "*" ).Any()
				&& !FileSystem.Data.FindDirectory( root ).Any() ) FileSystem.Data.DeleteDirectory( root );
			world.Clean();
		}
		check.True( !FileSystem.Data.DirectoryExists( root ), "the isolated folder test library was removed" );
		return check.Result();
	}
}
