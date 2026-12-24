using Sandbox.UI;

/// <summary>
/// The browser sheet builds (every label a phrase the engine resolves, since scripts can't translate
/// text), its buttons are Sandbox's UIButton, the tool's settings rows sit under it, its holding line
/// follows the tool, and its notices show a Blueprint phrase.
/// Clicking its buttons needs a mouse and is in the README's "not automated" list.
/// </summary>
public static class BlueprintBrowserTests
{
	// The script harness can resolve a mixture of cached and untranslated phrases.
	// Use the separate entry point in an English test scene with this addon's locale mounted.
	public static string Run() => CheckBrowser( false );

	public static string RunMountedEnglish() => CheckBrowser( true );

	static string CheckBrowser( bool mounted )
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
			var browser = BlueprintBrowser.Build( body, tool, "blueprint/__nav11_" + Guid.NewGuid() );
			check.True( browser is not null && browser.Parent == body, "the browser is built into the sheet" );
			if ( browser is null ) return check.Result();

			var labels = browser.Descendants.OfType<Label>().ToList();
			CheckActions( check, browser, body, mounted );
			check.True( browser.Descendants.OfType<TextEntry>().Count() == 1, "only the name field accepts text" );
			check.True( !labels.Any( x => x.Text is not null && x.Text.StartsWith( "#" ) ), "every label's phrase is taken as a token, none shows a raw #key" );

			// Sandbox draws only the custom sheet for a tool with one, so the browser adds the settings rows.
			var sheet = browser.Descendants.OfType<UISheet>().FirstOrDefault();
			check.True( sheet is not null && sheet == browser.SettingsSheet, "the browser holds a settings sheet" );
			// Count the six editable properties separately from the host's synced state.
			var rows = (sheet?.Target as IEnumerable<object>)?.ToList();
			check.True( rows is not null && rows.Count == 6, $"the sheet shows the six settings: {rows?.Count}" );
			CheckSettingsRows( check, sheet, tool, body, mounted );
			CheckNavigation( check, browser, mounted );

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
				check.True( BlueprintNotice.Show( "blueprint.refuse.missing" ) == notice, "the same notice is not stacked while it is up" );
				check.True( BlueprintOnce.Fresh( Connection.Local, "browser_test_line" ) && !BlueprintOnce.Fresh( Connection.Local, "browser_test_line" ), "a host line is said once while it is up" );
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

	static void CheckActions( BlueprintCheck check, BlueprintBrowser browser, Panel body, bool mounted )
	{
		var buttons = browser.Descendants.OfType<UIButton>().ToList();
		check.True( buttons.Count == 10, "the browser and picker use ten themed buttons" );
		check.True( !buttons.Any( x => x.Icon == "arrow_upward" || x.Text == "Up" ||
			x.Text == "#blueprint.browser.up" || x.Text == "blueprint.browser.up" ), "no Up action" );
		// RunTests loads .csx only. Resolve each expected token independently using a native label
		// in that environment. A mounted sheet must also show the exact English translations.
		var reference = body.AddChild<Label>();
		var keys = new List<string> { "save", "new_folder", "load", "rename", "move", "import", "export", "delete", "move_here", "cancel" };
		var english = new List<string> { "Save", "New folder", "Load", "Rename", "Move", "Import .dup", "Copy text", "Delete", "Move here", "Cancel" };
		var icons = new List<string> { "save", "create_new_folder", "upload", "edit", "drive_file_move", "file_download", "content_copy", "delete", "drive_file_move", "close" };
		for ( var i = 0; i < keys.Count; i++ )
		{
			var icon = icons[i];
			var moveHere = keys[i] == "move_here";
			var candidates = buttons.Where( x => x.Icon == icon && x.HasClass( "move-here" ) == moveHere ).ToList();
			var token = "#blueprint.browser." + keys[i];
			reference.Text = token;
			var expected = mounted ? english[i] : reference.Text;
			var button = candidates.FirstOrDefault();
			var captions = button is null ? new List<string>() : button.Descendants.OfType<Label>()
				.Where( x => x.ElementName != "iconpanel" ).Select( x => x.Text ).ToList();
			check.True( candidates.Count == 1 && !string.IsNullOrWhiteSpace( expected ) && !expected.StartsWith( "#" ) &&
				reference.Text == expected && captions.Contains( expected ) &&
				(button.Text == token || button.Text == expected),
				$"{keys[i]} expected [{expected}] token [{reference.Text}] button [{button?.Text}] captions [{string.Join( "|", captions )}]" );
		}
		reference.Delete( true );
	}

	static void CheckNavigation( BlueprintCheck check, BlueprintBrowser browser, bool mounted )
	{
		var crumbs = browser.Descendants.FirstOrDefault( x => x.HasClass( "crumbs" ) );
		check.True( crumbs is not null && !crumbs.Children.Any() && !browser.HasClass( "in-folder" ),
			"the library starts without a path or breadcrumb links" );
		if ( crumbs is null ) return;
		browser.Open( "Vehicles/Trains" );
		var links = crumbs.Children.OfType<Label>().Where( x => x.HasClass( "folder-link" ) ).ToList();
		check.True( browser.HasClass( "in-folder" ) && links.Count == 3 &&
			(links[0].Text == "Library" || (!mounted && links[0].Text == "blueprint.browser.library")) &&
			links[1].Text == "Vehicles" && links[2].Text == "Trains" &&
			!links[0].HasClass( "current" ) && !links[1].HasClass( "current" ) && links[2].HasClass( "current" ),
			"Library and parent precede the current nested folder" );
		check.True( crumbs.Children.OfType<IconPanel>().Count( x => x.Text == "chevron_right" ) == 2,
			"chevrons separate folder names" );
		check.True( !browser.Descendants.Any( x => x.HasClass( "path-row" ) || x.HasClass( "path" ) ) &&
			!browser.Descendants.OfType<Label>().Any( x => (x.Text ?? "").StartsWith( "/" ) ),
			"the old slash path is absent" );
		browser.Select( "engine" );
		browser.Delete();
		check.True( browser.ConfirmingDelete, "a first delete only arms the selection" );
		browser.Open( "" );
		check.True( !browser.ConfirmingDelete && browser.Selected is null && !browser.HasClass( "in-folder" ) &&
			!crumbs.Children.Any(), "returning to the library clears selection, confirmation and breadcrumbs" );
	}

	/// <summary>
	/// Builds the settings sheet's rows the way its Tick does and reads them through the rendered panels
	/// (the row labels are the settings' title phrases), so their order and a working control are checked
	/// without naming SerializedProperty.
	/// </summary>
	static void CheckSettingsRows( BlueprintCheck check, UISheet sheet, BlueprintTool tool, Panel body, bool mounted )
	{
		if ( sheet is null ) return;
		sheet.Rebuild();

		check.True( sheet.Descendants.OfType<UISheetGroup>().Count() == 2, $"the rows sit in two groups, copy and paste: {sheet.Descendants.OfType<UISheetGroup>().Count()}" );

		var rows = sheet.Descendants.OfType<UISheetRow>().ToList();
		check.True( rows.Count == 6, $"the sheet renders six rows: {rows.Count}" );

		// Resolve the ordered title tokens independently. Only the script harness may show a bare key.
		var reference = body.AddChild<Label>();
		var expected = new List<string> { "area_select", "area_size", "area_connected", "frozen", "original", "constraints" };
		var english = new List<string> { "Copy an area", "Area size", "Include linked props", "Paste frozen", "Use original position", "Keep constraints" };
		for ( var i = 0; i < expected.Count && i < rows.Count; i++ )
		{
			var label = rows[i].Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "label" ) );
			var text = label?.Text ?? "";
			var key = "blueprint.setting." + expected[i];
			reference.Text = "#" + key;
			check.True( text == reference.Text && (text == english[i] || (!mounted && text == key)),
				$"row {i} expected [{english[i]}] key [{key}] resolved [{reference.Text}] rendered [{text}]" );
		}
		reference.Delete( true );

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
