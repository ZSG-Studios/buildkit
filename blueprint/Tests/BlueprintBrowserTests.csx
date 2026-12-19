using Sandbox.UI;

/// <summary>
/// The browser sheet builds (every label a phrase the engine resolves, since scripts can't translate
/// text), its holding line follows the tool, and its notices show a Blueprint phrase.
/// Clicking its buttons needs a mouse and is in the README's "not automated" list.
/// </summary>
public static class BlueprintBrowserTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -7 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "blueprint_test_browser_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		var body = new Panel();
		try
		{
			var browser = BlueprintBrowser.Build( body, tool );
			check.True( browser is not null && browser.Parent == body, "the browser is built into the sheet" );
			if ( browser is null ) return check.Result();

			var labels = browser.Descendants.OfType<Label>().ToList();
			// Phrases resolve to English in a game with Blueprint mounted, and to their key where it isn't (the
			// test harness): either way the "#" is gone, so the engine took the text as a token.
			check.True( labels.Any( x => x.Text == "Save" || x.Text == "blueprint.browser.save" ), "the Save button shows its phrase" );
			check.True( labels.Any( x => x.Text == "Import" || x.Text == "blueprint.browser.import_heading" ), "the import heading shows its phrase" );
			check.True( !labels.Any( x => x.Text is not null && x.Text.StartsWith( "#" ) ), "every label's phrase is taken as a token, none shows a raw #key" );

			browser.ShowHolding();
			var empty = browser.HoldingText;
			check.True( !empty.TrimEnd().EndsWith( "2" ), $"nothing held shows no count: {empty}" );

			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			check.Equal( null, tool.Use( world.LastText ), "the tool loads it" );

			browser.ShowHolding();
			var held = browser.HoldingText;
			check.True( held != empty, $"the holding line changes once something is held: {held}" );
			check.True( held.EndsWith( " 2" ), $"it shows the object count: {held}" );

			// Notices
			check.True( BlueprintNotice.Show( null ) is null && BlueprintNotice.Show( "" ) is null, "no phrase, no notice" );
			var notice = BlueprintNotice.Show( "blueprint.refuse.missing" );
			check.True( notice is not null || Notices.Current is null, "a scene with notices shows one" );
			if ( notice is not null )
			{
				var text = notice.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "text" ) );
				check.True( text is not null && text.Tokenize, "the notice's text is a language token" );
				check.True( text is not null && !text.Text.StartsWith( "#" ) && text.Text.Contains( "missing" ) || text?.Text == "That file is gone", $"and shows the phrase, not a raw #key: {text?.Text}" );
				notice.Delete( true );
			}
		}
		finally
		{
			body.Delete( true );
			holder.DestroyImmediate();
			world.Clean();
		}

		return check.Result();
	}
}
