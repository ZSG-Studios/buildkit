using Sandbox.UI;

/// <summary>
/// The browser deletes in two clicks: the first arms Delete (its button reads "Click again to delete"),
/// a second on the same selection deletes, and choosing something else or any other action disarms it.
/// With no blueprint selected, Delete removes the open folder (only when it is empty) and goes up.
/// Runs on a library of its own, so the player's blueprints are never touched.
/// </summary>
public static class BlueprintBrowserDeleteTests
{
	const string Root = "blueprint/__buildkit_browser_tests__";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 0 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "blueprint_test_browser_delete_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		var body = new Panel();
		var library = new BlueprintLibrary( Root );
		Clear();
		try
		{
			var origin = new Transform( world.Base );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { world.Prop( Vector3.Zero ) }, origin ), origin );
			check.Equal( null, library.Save( "", "car", text ), "a blueprint to delete" );
			check.Equal( null, library.Save( "", "boat", text ), "and one to keep" );
			check.Equal( null, library.CreateFolder( "", "empty" ), "an empty folder" );
			check.Equal( null, library.Save( "full", "plane", text ), "and a folder with a blueprint" );

			var browser = BlueprintBrowser.Build( body, tool, Root );
			var button = browser.Descendants.OfType<UIButton>().FirstOrDefault( x => x.Text == "#blueprint.browser.delete" || x.Text == "blueprint.browser.delete" || x.Text == "Delete" );
			check.True( button is not null, "the browser has a Delete button" );

			// File: two clicks.
			browser.Select( "car" );
			browser.Delete();
			check.True( library.Exists( "", "car" ), "one click deletes nothing" );
			check.True( browser.ConfirmingDelete, "it arms Delete" );
			check.True( button is null || (button.Text ?? "").Contains( "confirm_delete" ) || button.Text == "Click again to delete", $"the button asks for a second click: {button?.Text}" );
			browser.Delete();
			check.True( !library.Exists( "", "car" ), "the second click deletes" );
			check.True( library.Exists( "", "boat" ), "only the selected blueprint" );
			check.True( !browser.ConfirmingDelete, "and disarms" );
			check.True( button is null || !(button.Text ?? "").Contains( "confirm_delete" ), "the button reads Delete again" );

			// Choosing something else disarms it.
			browser.Select( "boat" );
			browser.Delete();
			check.True( browser.ConfirmingDelete, "armed for the boat" );
			browser.Open( "" );
			check.True( !browser.ConfirmingDelete, "opening a folder disarms it" );
			browser.Select( "boat" );
			browser.Delete();
			browser.CancelDelete();
			browser.Delete();
			check.True( library.Exists( "", "boat" ), "a click after disarming only arms again" );
			browser.CancelDelete();

			// Folders: an empty one goes in two clicks, then the browser goes up; a full one stays.
			browser.Open( "empty" );
			check.Equal( "empty", browser.Folder, "the folder is open" );
			check.True( browser.Selected is null, "with nothing selected" );
			browser.Delete();
			check.True( library.Folders( "" ).Contains( "empty" ), "one click deletes no folder" );
			browser.Delete();
			check.True( !library.Folders( "" ).Contains( "empty" ), "the second removes the empty folder" );
			check.Equal( "", browser.Folder, "and goes up" );

			browser.Open( "full" );
			browser.Delete();
			browser.Delete();
			check.True( library.Folders( "" ).Contains( "full" ), "a folder with blueprints stays" );
			check.True( library.Exists( "full", "plane" ), "with its blueprint" );

			browser.Open( "" );
			browser.Delete();
			check.True( !browser.ConfirmingDelete, "at the top with nothing selected there is nothing to delete" );
		}
		finally
		{
			body.Delete( true );
			holder.DestroyImmediate();
			Clear();
			world.Clean();
		}

		return check.Result();
	}

	static void Clear()
	{
		if ( !FileSystem.Data.DirectoryExists( Root ) ) return;

		FileSystem.Data.DeleteDirectory( Root, true );
	}
}
