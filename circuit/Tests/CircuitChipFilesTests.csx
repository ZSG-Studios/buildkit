/// <summary>
/// The chip file library under FileSystem.Data: paths are cleaned (no "..", backslashes, drive
/// letters or empty parts), files save, list (sorted, folders included), load and delete, and
/// oversized text and missing files are refused. Uses its own test folder and removes it.
/// </summary>
public static class CircuitChipFilesTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var guard = new CircuitChipDiscardGuard();
		check.True( !guard.Allow( "new", "A = 1", "", 10, false ), "unsaved draft needs confirmation" );
		check.True( !guard.Allow( "new", "A = 2", "", 11, false ), "same-length edit needs a fresh confirmation" );
		check.True( guard.Allow( "new", "A = 2", "", 12, false ), "unchanged draft confirms" );
		check.True( !guard.Allow( "new", "A = 2", "", 13, false ), "confirmation is consumed" );

		var files = new CircuitChipFiles( "circuit/chips_test" );
		try
		{
			check.Equal( "my chip", CircuitChipFiles.CleanPath( "my chip" ), "plain names" );
			check.Equal( "lib/math-2_x", CircuitChipFiles.CleanPath( "lib/math-2_x" ), "folders" );
			check.Equal( "a", CircuitChipFiles.CleanPath( "  a  " ), "outer spaces are trimmed" );
			foreach ( var bad in new[] { "", " ", "..", "../x", "a/../b", "a\\b", "c:x", "/a", "a/", "a//b", "a.txt", "a/ b", new string( 'x', 65 ), "a/b/c/d/e/f/g/h/i/j" } )
				check.True( CircuitChipFiles.CleanPath( bad ) is null, $"'{bad}' is refused" );

			check.Equal( null, files.Save( "zeta", "Z = 1", 100 ), "save" );
			check.Equal( null, files.Save( "lib/alpha", "A = 1", 100 ), "save in a folder" );
			check.Equal( null, files.Save( "Beta", "B = 1", 100 ), "save another" );
			check.Equal( "Beta|lib/alpha|zeta", string.Join( "|", files.List() ), "list is sorted and includes folders" );
			check.Equal( "A = 1", files.Load( "lib/alpha" ), "load" );
			check.True( files.Exists( "zeta" ) && !files.Exists( "nope" ), "exists" );
			check.Equal( null, files.Save( "zeta", "Z = 2", 100 ), "save replaces" );
			check.Equal( "Z = 2", files.Load( "zeta" ), "with the new text" );
			check.Equal( "circuit.chip.refuse.bad_name", files.Save( "../escape", "x", 100 ), "bad names can't save" );
			check.Equal( "circuit.chip.refuse.too_big", files.Save( "big", new string( 'x', 101 ), 100 ), "too big" );
			check.True( !files.Exists( "big" ), "nothing saved" );
			check.Equal( null, files.Load( "../../secret" ), "bad names load nothing" );
			check.Equal( null, files.Delete( "zeta" ), "delete" );
			check.True( !files.Exists( "zeta" ), "it's gone" );
			check.Equal( "circuit.chip.refuse.missing", files.Delete( "zeta" ), "deleting again is refused" );
			check.Equal( "circuit.chip.refuse.missing", files.Delete( "../x" ), "bad names can't delete" );
			check.Equal( 0, new CircuitChipFiles( "circuit/chips_test_none" ).List().Count, "an empty library lists nothing" );
		}
		finally
		{
			if ( FileSystem.Data.DirectoryExists( "circuit/chips_test" ) ) FileSystem.Data.DeleteDirectory( "circuit/chips_test", true );
		}

		return check.Result();
	}
}
