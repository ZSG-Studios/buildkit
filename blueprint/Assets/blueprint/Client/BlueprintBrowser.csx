using Sandbox.UI;

/// <summary>
/// The blueprint browser sheet: the player's library (folders and files), saving the held blueprint,
/// loading, renaming and deleting, exporting a blueprint's text to the clipboard and importing text
/// pasted in. Presentation only: files live on this machine, and loading hands the blueprint to the
/// tool, which uploads it to the host.
/// </summary>
public sealed class BlueprintBrowser : Panel
{
	readonly BlueprintLibrary library = new();
	BlueprintTool tool;
	string folder = "";
	string selected;
	TextEntry nameEntry;
	TextEntry importEntry;
	Label holding;
	Label holdingCount;
	Label path;
	Panel list;
	int lastCount = -1;

	/// <summary>
	/// Adds a browser for <paramref name="tool"/> to a settings sheet body, and returns it.
	/// </summary>
	public static BlueprintBrowser Build( Panel body, BlueprintTool tool )
	{
		var browser = body.AddChild<BlueprintBrowser>( "blueprint-browser" );
		browser.StyleSheet.Load( "/blueprint/Client/BlueprintBrowser.scss" );
		browser.Bind( tool );
		return browser;
	}

	/// <summary>
	/// The line saying what the player holds: a phrase, and the object count beside it.
	/// </summary>
	public string HoldingText => holding?.Text + " " + holdingCount?.Text;

	void Bind( BlueprintTool owner )
	{
		tool = owner;

		var holdingRow = AddChild<Panel>( "row" );
		holding = holdingRow.AddChild<Label>( "holding" );
		holdingCount = holdingRow.AddChild<Label>( "holding" );

		var nameRow = AddChild<Panel>( "row" );
		nameEntry = nameRow.AddChild<TextEntry>( "name" );
		nameEntry.Placeholder = "#blueprint.browser.name";
		AddButton( nameRow, "save", "blueprint.browser.save", Save );
		AddButton( nameRow, "create_new_folder", "blueprint.browser.new_folder", NewFolder );

		var pathRow = AddChild<Panel>( "row path-row" );
		AddButton( pathRow, "arrow_upward", "blueprint.browser.up", Up );
		path = pathRow.AddChild<Label>( "path" );

		list = AddChild<Panel>( "list" );

		var fileRow = AddChild<Panel>( "row" );
		AddButton( fileRow, "upload", "blueprint.browser.load", Load );
		AddButton( fileRow, "edit", "blueprint.browser.rename", Rename );
		AddButton( fileRow, "delete", "blueprint.browser.delete", Delete );
		AddButton( fileRow, "content_copy", "blueprint.browser.export", Export );

		AddChild<Label>( "heading" ).Text = "#blueprint.browser.import_heading";
		var importRow = AddChild<Panel>( "row" );
		importEntry = importRow.AddChild<TextEntry>( "name" );
		importEntry.Placeholder = "#blueprint.browser.import_hint";
		AddButton( importRow, "content_paste", "blueprint.browser.import", Import );

		// Sandbox draws only the custom sheet for a tool that has one, so the [Property] rows go here.
		SettingsSheet = AddChild<UISheet>( "blueprint-settings" );
		SettingsSheet.Target = Game.TypeLibrary.GetSerializedObject( tool ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();

		Refresh();
	}

	/// <summary>
	/// The tool's ordinary settings rows (area, paste options), drawn under the browser.
	/// </summary>
	public UISheet SettingsSheet { get; set; }

	static void AddButton( Panel row, string icon, string phrase, System.Action action )
	{
		var button = row.AddChild<UIButton>();
		button.Text = "#" + phrase;
		button.Icon = icon;
		button.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			action();
			e.StopPropagation();
		} );
	}

	public override void Tick()
	{
		base.Tick();
		ShowHolding();
	}

	/// <summary>
	/// Brings the holding line up to date with the tool. Runs every tick; changes the labels only when
	/// the count changed.
	/// </summary>
	public void ShowHolding()
	{
		var count = tool?.CopyCount ?? 0;
		if ( count == lastCount ) return;

		lastCount = count;
		holding.Text = count > 0 ? "#blueprint.browser.held" : "#blueprint.browser.empty";
		holdingCount.Text = count > 0 ? count.ToString() : "";
	}

	void Refresh()
	{
		path.Text = "/" + folder;
		list.DeleteChildren( true );

		foreach ( var name in library.Folders( folder ) )
		{
			var child = BlueprintLibrary.Join( folder, name );
			AddEntry( list, "folder", name, false, () => Open( child ) );
		}

		foreach ( var name in library.Blueprints( folder ) )
		{
			var file = name;
			AddEntry( list, "description", name, file == selected, () => Select( file ) );
		}
	}

	static void AddEntry( Panel parent, string icon, string text, bool isSelected, System.Action action )
	{
		var entry = parent.AddChild<Panel>( "entry" );
		entry.SetClass( "selected", isSelected );
		entry.AddChild<IconPanel>( "icon" ).Text = icon;
		entry.AddChild<Label>( "text" ).Text = text;
		entry.AddChild<IconPanel>( "check" ).Text = "check";
		entry.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			action();
			e.StopPropagation();
		} );
	}

	void Open( string child )
	{
		folder = child;
		selected = null;
		Refresh();
	}

	void Up() => Open( BlueprintLibrary.Parent( folder ) );

	void Select( string name )
	{
		selected = name;
		nameEntry.Text = name;
		Refresh();
	}

	string TypedName() => BlueprintLibrary.CleanName( nameEntry.Text );

	void Save()
	{
		if ( tool?.CopyText is not { } text )
		{
			Tell( "blueprint.refuse.no_copy" );
			return;
		}

		var name = TypedName();
		Done( library.Save( folder, name, text, name == selected ), name );
	}

	void NewFolder() => Done( library.CreateFolder( folder, TypedName() ), selected );

	void Load()
	{
		if ( selected is null ) return;

		var text = library.Load( folder, selected );
		Tell( text is null ? "blueprint.refuse.missing" : tool.Use( text ) );
	}

	void Rename()
	{
		if ( selected is null ) return;

		var name = TypedName();
		Done( library.Rename( folder, selected, name ), name );
	}

	void Delete()
	{
		if ( selected is null ) return;

		Done( library.Delete( folder, selected ), null );
	}

	// The selected blueprint's text goes to the system clipboard, to share outside the game.
	void Export()
	{
		if ( selected is null ) return;

		var text = library.Load( folder, selected );
		if ( text is null )
		{
			Tell( "blueprint.refuse.missing" );
			return;
		}

		Clipboard.SetText( text );
		Tell( "blueprint.browser.exported" );
	}

	// Blueprint text pasted into the import field is saved under the typed name.
	void Import()
	{
		var name = TypedName();
		var reason = library.Save( folder, name, importEntry.Text ?? "", false );
		if ( reason is null ) importEntry.Text = "";
		Done( reason, name );
	}

	// After a change: show a refusal, or select what changed and redraw.
	void Done( string reason, string select )
	{
		if ( reason is not null )
		{
			Tell( reason );
			return;
		}

		selected = select;
		Refresh();
	}

	static void Tell( string phrase ) => BlueprintNotice.Show( phrase );
}
