using Sandbox.UI;

/// <summary>
/// The browser sheet builds (every label a phrase the engine resolves, since scripts can't translate
/// text), its buttons are Sandbox's UIButton, the tool's settings rows sit under it, its holding line
/// follows the tool, and its notices show a Blueprint phrase.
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

			// Sandbox draws only the custom sheet for a tool with one, so the browser adds the settings rows.
			var sheet = browser.Descendants.OfType<UISheet>().FirstOrDefault();
			check.True( sheet is not null && sheet == browser.SettingsSheet, "the browser holds a settings sheet" );
			// Scripts can't name SerializedProperty or read its Name, so the rows are counted: one per
			// [Property] setting (Copy an area, Area size, Area takes connected, Paste frozen, Paste at
			// original position, Keep constraints), none for the host's synced state.
			var rows = (sheet?.Target as IEnumerable<object>)?.ToList();
			check.True( rows is not null && rows.Count == 6, $"the sheet shows the six settings: {rows?.Count}" );
			CheckSettingsRows( check, sheet, tool );
			check.True( browser.Descendants.OfType<UIButton>().Count() == 8, $"the browser's eight buttons are Sandbox's themed buttons: {browser.Descendants.OfType<UIButton>().Count()}" );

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
				check.True( (text is not null && !text.Text.StartsWith( "#" ) && text.Text.Contains( "missing" )) || text?.Text == "That file is gone", $"and shows the phrase, not a raw #key: {text?.Text}" );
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

	/// <summary>
	/// Builds the settings sheet's rows the way its Tick does and reads them through the rendered panels
	/// (the row labels are the settings' title phrases), so their order and a working control are checked
	/// without naming SerializedProperty.
	/// </summary>
	static void CheckSettingsRows( BlueprintCheck check, UISheet sheet, BlueprintTool tool )
	{
		if ( sheet is null ) return;
		sheet.Rebuild();

		check.True( sheet.Descendants.OfType<UISheetGroup>().Count() == 2, $"the rows sit in two groups, copy and paste: {sheet.Descendants.OfType<UISheetGroup>().Count()}" );

		var rows = sheet.Descendants.OfType<UISheetRow>().ToList();
		check.True( rows.Count == 6, $"the sheet renders six rows: {rows.Count}" );

		// Each label is the setting's phrase: English with Blueprint mounted, its key in the harness.
		var expected = new List<string> { "area_select", "area_size", "area_connected", "frozen", "original", "constraints" };
		var english = new List<string> { "Copy an area", "Area size", "Area takes connected", "Paste frozen", "Paste at original position", "Keep constraints" };
		for ( var i = 0; i < expected.Count && i < rows.Count; i++ )
		{
			var label = rows[i].Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "label" ) );
			var text = label?.Text ?? "";
			check.True( text == "blueprint.setting." + expected[i] || text == english[i], $"row {i} is {expected[i]}: {text}" );
		}

		// The first row's switch edits the tool's Copy an area setting.
		var first = rows.FirstOrDefault()?.Descendants.OfType<SwitchControl>().FirstOrDefault();
		check.True( first is not null, "the Copy an area row is a switch" );
		if ( first is null ) return;

		var before = tool.AreaSelect;
		first.Value = !before;
		check.True( tool.AreaSelect == !before, "turning the switch changes the tool's setting" );
		tool.AreaSelect = before;
		check.True( first.Value == before, "and the switch follows the tool" );
	}
}
