/// <summary>
/// Library names and folders are cleaned so a file can never leave the library.
/// </summary>
public static class BlueprintLibraryNamesTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();

		check.Equal( "My Car_2 (v3)", BlueprintLibrary.CleanName( "  My Car_2 (v3)  " ), "a fine name is only trimmed" );
		check.Equal( "etcpasswd", BlueprintLibrary.CleanName( "../etc/passwd" ), "path characters are dropped" );
		check.Equal( "ab", BlueprintLibrary.CleanName( "a:b*?" ), "reserved characters are dropped" );
		check.Equal( null, BlueprintLibrary.CleanName( "../.." ), "a name of only path characters is refused" );
		check.Equal( null, BlueprintLibrary.CleanName( "   " ), "a blank name is refused" );
		check.Equal( BlueprintLibrary.MaxNameLength, BlueprintLibrary.CleanName( new string( 'x', 200 ) ).Length, "long names are cut" );

		check.Equal( "", BlueprintLibrary.CleanFolder( null ), "no folder is the top" );
		check.Equal( "cars/fast", BlueprintLibrary.CleanFolder( "cars/fast/" ), "a folder path is kept" );
		check.Equal( "cars/fast", BlueprintLibrary.CleanFolder( "cars\\fast" ), "backslashes become slashes" );
		check.Equal( null, BlueprintLibrary.CleanFolder( "cars/../.." ), "parent steps are refused" );
		check.Equal( null, BlueprintLibrary.CleanFolder( "a/b/c/d/e/f/g/h/i" ), "folders nested too deep are refused" );

		check.Equal( "cars", BlueprintLibrary.Parent( "cars/fast" ), "the parent of a nested folder" );
		check.Equal( "", BlueprintLibrary.Parent( "cars" ), "the parent of a top folder is the top" );
		check.Equal( "cars/fast", BlueprintLibrary.Join( "cars", "fast" ), "Join adds a slash" );
		check.Equal( "fast", BlueprintLibrary.Join( "", "fast" ), "Join at the top adds nothing" );

		return check.Result();
	}
}
