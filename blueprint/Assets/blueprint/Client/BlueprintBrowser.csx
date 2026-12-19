using Sandbox.UI;

/// <summary>
/// The blueprint browser sheet: the player's library (folders and files), saving the held blueprint,
/// loading, renaming, deleting, and moving blueprints to and from Sandbox's Duplicator saves.
/// Presentation only: files live on this machine, and loading hands the blueprint to the tool, which
/// uploads it to the host.
/// </summary>
public sealed class BlueprintBrowser : Panel
{
	readonly BlueprintLibrary library = new();
	BlueprintTool tool;
	string folder = "";
	string selected;
	TextEntry nameEntry;
	Label holding;
	Label path;
	Panel list;
	Panel imports;
	string lastHolding;

	/// <summary>
	/// Adds a browser for <paramref name="tool"/> to a settings sheet body.
	/// </summary>
	public static void Build( Panel body, BlueprintTool tool )
	{
		var browser = body.AddChild<BlueprintBrowser>( "blueprint-browser" );
		browser.StyleSheet.Load( "/blueprint/Client/BlueprintBrowser.scss" );
		browser.Bind( tool );
	}

	void Bind( BlueprintTool owner )
	{
		tool = owner;

		holding = AddChild<Label>( "holding" );

		var nameRow = AddChild<Panel>( "row" );
		nameEntry = nameRow.AddChild<TextEntry>( "name" );
		nameEntry.Placeholder = Game.Language.GetPhrase( "blueprint.browser.name" );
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
		AddButton( fileRow, "ios_share", "blueprint.browser.export", Export );

		AddChild<Label>( "heading" ).Text = Game.Language.GetPhrase( "blueprint.browser.imports" );
		imports = AddChild<Panel>( "list imports" );

		Refresh();
	}

	static void AddButton( Panel row, string icon, string phrase, System.Action action )
	{
		var button = row.AddChild<Panel>( "button" );
		button.AddChild<Label>( "icon" ).Text = icon;
		button.AddChild<Label>( "text" ).Text = Game.Language.GetPhrase( phrase );
		button.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			action();
			e.StopPropagation();
		} );
	}

	public override void Tick()
	{
		base.Tick();

		var text = tool?.Copy is { } copy
			? Game.Language.GetPhrase( "blueprint.status.holding", new() { { "count", copy.Count.ToString() } } )
			: Game.Language.GetPhrase( "blueprint.browser.empty" );

		if ( text == lastHolding ) return;
		lastHolding = text;
		holding.Text = text;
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

		imports.DeleteChildren( true );
		foreach ( var entry in BlueprintExchange.DuplicatorSaves() )
		{
			var save = entry;
			AddEntry( imports, "download", save.Name, false, () => Import( save ) );
		}
	}

	static void AddEntry( Panel parent, string icon, string text, bool isSelected, System.Action action )
	{
		var entry = parent.AddChild<Panel>( "entry" );
		entry.SetClass( "selected", isSelected );
		entry.AddChild<Label>( "icon" ).Text = icon;
		entry.AddChild<Label>( "text" ).Text = text;
		entry.AddChild<Label>( "icon check" ).Text = "check";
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
		Done( library.Save( folder, name, text, overwrite: name == selected ), name );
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

	void Export()
	{
		if ( selected is null ) return;

		Tell( BlueprintExchange.Export( library, folder, selected, out _ ) ?? "blueprint.browser.exported" );
	}

	void Import( BlueprintDuplicatorSave save ) => Done( BlueprintExchange.Import( library, save.Id, folder ), BlueprintLibrary.CleanName( save.Name ) );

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

	static void Tell( string phrase )
	{
		if ( phrase is null ) return;

		var refused = phrase.Contains( ".refuse." );
		Notices.AddNotice( refused ? "block" : "check_circle", refused ? BlueprintLook.Invalid : BlueprintLook.Accent, Game.Language.GetPhrase( phrase ), 3 );
	}
}
