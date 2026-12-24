using Sandbox.UI;

/// <summary>
/// The blueprint browser sheet: the player's library (folders and files), saving the held blueprint,
/// loading, renaming and deleting (in two clicks: the first arms Delete, a second within a few seconds
/// deletes), offering one as text to copy and importing local .dup files.
/// Presentation only: files live on this machine, and loading hands the blueprint to the
/// tool, which uploads it to the host.
/// </summary>
public sealed class BlueprintBrowser : Panel
{
	/// <summary>
	/// Seconds an armed Delete waits for its second click.
	/// </summary>
	public const double ConfirmSeconds = 3.0;

	BlueprintLibrary library;
	UIButton deleteButton;
	string pendingDelete;
	double pendingSince = -1e9;
	BlueprintTool tool;
	string folder = "";
	string selected;
	TextEntry nameEntry;
	bool importing;
	string moveFrom;
	string moving;
	BlueprintCopyField copyField;
	Label holding;
	Label holdingCount;
	Panel breadcrumbs;
	Panel list;
	Panel entries;
	int lastCount = -1;
	// What each clickable panel does, as data: a listener dies at a script reload, an override and fields survive it.
	readonly Dictionary<Panel, BlueprintClick> clicks = new();

	/// <summary>
	/// Adds a browser for <paramref name="tool"/> to a settings sheet body, and returns it.
	/// </summary>
	public static BlueprintBrowser Build( Panel body, BlueprintTool tool ) => Build( body, tool, "blueprint" );

	/// <summary>
	/// Adds a browser for <paramref name="tool"/> over the library in <paramref name="root"/> (under
	/// FileSystem.Data) to a settings sheet body, and returns it. Tests use their own root.
	/// </summary>
	public static BlueprintBrowser Build( Panel body, BlueprintTool tool, string root )
	{
		var browser = body.AddChild<BlueprintBrowser>( "blueprint-browser" );
		browser.StyleSheet.Load( "/blueprint/Client/BlueprintBrowser.scss" );
		browser.library = new BlueprintLibrary( root );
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

		nameEntry = AddChild<TextEntry>( "name edit-row" );
		nameEntry.Placeholder = "#blueprint.browser.name";
		nameEntry.Tooltip = "#blueprint.browser.name_tip";
		var nameRow = AddChild<Panel>( "row edit-row file-actions" );
		AddButton( nameRow, "save", "blueprint.browser.save" );
		AddButton( nameRow, "create_new_folder", "blueprint.browser.new_folder" );

		breadcrumbs = AddChild<Panel>( "crumbs" );

		AddChild<Label>( "import-hint" ).Text = "#blueprint.browser.import_hint";

		list = AddChild<Panel>( "list" );
		entries = list.AddChild<Panel>( "entries" );

		var fileRow = AddChild<Panel>( "row edit-row file-actions" );
		AddButton( fileRow, "upload", "blueprint.browser.load" );
		AddButton( fileRow, "edit", "blueprint.browser.rename" );
		AddButton( fileRow, "drive_file_move", "blueprint.browser.move" );

		var actions = AddChild<Panel>( "row edit-row file-actions" );
		AddButton( actions, "file_download", "blueprint.browser.import" );
		AddButton( actions, "content_copy", "blueprint.browser.export" );
		deleteButton = AddButton( actions, "delete", "blueprint.browser.delete" );
		copyField = AddChild<BlueprintCopyField>( "copy-field" );

		var picker = AddChild<Panel>( "row picker file-actions" );
		AddButton( picker, "drive_file_move", "blueprint.browser.move_here" ).AddClass( "move-here" );
		AddButton( picker, "close", "blueprint.browser.cancel" );

		// Sandbox draws only the custom sheet for a tool that has one, so the [Property] rows go here.
		SettingsSheet = AddChild<UISheet>( "blueprint-settings" );
		SettingsSheet.Target = Game.TypeLibrary.GetSerializedObject( tool ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();

		Refresh();
	}

	/// <summary>
	/// The tool's ordinary settings rows (area, paste options), drawn under the browser.
	/// </summary>
	public UISheet SettingsSheet { get; set; }

	UIButton AddButton( Panel row, string icon, string phrase )
	{
		var button = row.AddChild<UIButton>();
		button.AddClass( "library-action" );
		button.Text = "#" + phrase;
		button.Icon = icon;
		button.Tooltip = "#" + phrase + "_tip";
		clicks[button] = new BlueprintClick { Action = phrase };

		return button;
	}

	protected override void OnClick( MousePanelEvent e )
	{
		for ( var panel = e.Target; panel is not null && panel != this; panel = panel.Parent )
		{
			if ( !clicks.TryGetValue( panel, out var click ) ) continue;
			e.StopPropagation();
			Press( click );
			return;
		}

		base.OnClick( e );
	}

	void Press( BlueprintClick click )
	{
		switch ( click.Action )
		{
			case "blueprint.browser.save": Save(); break;
			case "blueprint.browser.new_folder": NewFolder(); break;
			case "blueprint.browser.load": Load(); break;
			case "blueprint.browser.rename": Rename(); break;
			case "blueprint.browser.move": BeginMove(); break;
			case "blueprint.browser.import": BeginImport(); break;
			case "blueprint.browser.export": Export(); break;
			case "blueprint.browser.delete": Delete(); break;
			case "blueprint.browser.move_here": MoveHere(); break;
			case "blueprint.browser.cancel": CancelPicker(); break;
			case "import": Import( click.Value ); break;
			case "folder": Open( click.Value ); break;
			case "file": Select( click.Value ); break;
		}
	}

	public override void Tick()
	{
		base.Tick();
		ShowHolding();

		// An armed Delete that wasn't clicked again in time goes back to plain Delete.
		if ( pendingDelete is not null && !ConfirmingDelete ) CancelDelete();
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
		// Whatever was offered for copying may no longer be the selection.
		copyField.RemoveClass( "offering" );
		RefreshFolders();
		SetClass( "importing", importing );
		SetClass( "moving", moving is not null );
		// Keep the scrolling panel and its native scrollbar alive across selection changes.
		entries.DeleteChildren( true );
		foreach ( var gone in clicks.Keys.Where( x => !x.IsValid() ).ToList() ) clicks.Remove( gone );

		if ( importing )
		{
			foreach ( var file in library.ImportFiles() )
			{
				var source = file;
				AddEntry( entries, "file_download", source, false, "import", source );
			}
			return;
		}

		foreach ( var name in library.Folders( folder ) )
		{
			var child = BlueprintLibrary.Join( folder, name );
			AddEntry( entries, "folder", name, false, "folder", child );
		}

		if ( moving is not null ) return;
		foreach ( var name in library.Blueprints( folder ) )
		{
			var file = name;
			AddEntry( entries, "description", name, file == selected, "file", file );
		}
	}

	void AddEntry( Panel parent, string icon, string text, bool isSelected, string action, string value )
	{
		var entry = parent.AddChild<Panel>( "entry" );
		entry.SetClass( "folder", icon == "folder" );
		entry.SetClass( "selected", isSelected );
		entry.AddChild<IconPanel>( "icon" ).Text = icon;
		entry.AddChild<Label>( "text" ).Text = text;
		entry.AddChild<IconPanel>( "check" ).Text = "check";
		clicks[entry] = new BlueprintClick { Action = action, Value = value };
	}

	/// <summary>
	/// Opens folder <paramref name="child"/> (a path under the library's root), selecting nothing.
	/// </summary>
	public void Open( string child )
	{
		CancelDelete();
		folder = child;
		selected = null;
		list.ScrollOffset = Vector2.Zero;
		Refresh();
	}

	void RefreshFolders()
	{
		breadcrumbs.DeleteChildren( true );
		SetClass( "in-folder", folder != "" );
		if ( folder == "" ) return;
		AddFolderLink( "#blueprint.browser.library", "" );

		var current = "";
		foreach ( var part in folder.Split( '/' ) )
		{
			current = BlueprintLibrary.Join( current, part );
			breadcrumbs.AddChild<IconPanel>( "separator" ).Text = "chevron_right";
			AddFolderLink( part, current );
		}
	}

	void AddFolderLink( string title, string destination )
	{
		var label = breadcrumbs.AddChild<Label>( "folder-link" );
		label.Text = title;
		if ( destination == folder ) label.AddClass( "current" );
		else clicks[label] = new BlueprintClick { Action = "folder", Value = destination };
	}

	/// <summary>
	/// Selects the blueprint <paramref name="name"/> in the open folder.
	/// </summary>
	public void Select( string name )
	{
		if ( name != selected ) CancelDelete();
		selected = name;
		nameEntry.Text = name;
		Refresh();
	}

	string TypedName() => BlueprintLibrary.CleanName( nameEntry.Text );

	void Save()
	{
		CancelDelete();
		if ( tool?.CopyText is not { } text )
		{
			Tell( "blueprint.refuse.no_copy" );
			return;
		}

		var name = TypedName();
		Done( library.Save( folder, name, text, name == selected ), name );
	}

	void NewFolder()
	{
		CancelDelete();
		var name = TypedName();
		var reason = library.CreateFolder( folder, name );
		if ( reason is not null ) { Tell( reason ); return; }
		nameEntry.Text = "";
		Open( BlueprintLibrary.Join( folder, name ) );
	}

	void Load()
	{
		CancelDelete();
		if ( selected is null ) return;

		var text = library.Load( folder, selected );
		Tell( text is null ? "blueprint.refuse.missing" : tool.Use( text ) );
	}

	void Rename()
	{
		CancelDelete();
		if ( selected is null ) return;

		var name = TypedName();
		Done( library.Rename( folder, selected, name ), name );
	}

	/// <summary>
	/// The open folder, a path under the library's root ("" at the top).
	/// </summary>
	public string Folder => folder;

	/// <summary>
	/// The selected blueprint in the open folder, or null.
	/// </summary>
	public string Selected => selected;

	/// <summary>
	/// True while Delete is armed and waits for its second click.
	/// </summary>
	public bool ConfirmingDelete => pendingDelete is not null && RealTime.Now - pendingSince <= ConfirmSeconds;

	/// <summary>
	/// Deletes the selected blueprint or, with none selected, the open folder (only when it is empty),
	/// in two clicks: the first arms Delete (the button reads "Click again to delete"), a second within
	/// <see cref="ConfirmSeconds"/> on the same selection deletes. Any other action, or choosing
	/// something else, disarms it.
	/// </summary>
	public void Delete()
	{
		var target = selected is not null ? "file:" + folder + "/" + selected : folder != "" ? "folder:" + folder : null;
		if ( target is null ) return;

		if ( !ConfirmingDelete || pendingDelete != target )
		{
			pendingDelete = target;
			pendingSince = RealTime.Now;
			ShowDeleteLabel( true );
			return;
		}

		CancelDelete();
		if ( selected is not null )
		{
			Done( library.Delete( folder, selected ), null );
			return;
		}

		var reason = library.DeleteFolder( folder );
		if ( reason is not null )
		{
			Tell( reason );
			return;
		}

		Open( BlueprintLibrary.Parent( folder ) );
	}

	/// <summary>
	/// Disarms an armed Delete.
	/// </summary>
	public void CancelDelete()
	{
		if ( pendingDelete is null ) return;

		pendingDelete = null;
		ShowDeleteLabel( false );
	}

	void ShowDeleteLabel( bool confirm )
	{
		if ( deleteButton is null ) return;
		deleteButton.Text = confirm ? "#blueprint.browser.confirm_delete" : "#blueprint.browser.delete";
		deleteButton.Tooltip = confirm ? "#blueprint.browser.confirm_delete_tip" : "#blueprint.browser.delete_tip";
	}

	// The selected blueprint's text goes to the system clipboard, to share outside the game.
	void Export()
	{
		CancelDelete();
		if ( selected is null ) return;

		var text = library.Load( folder, selected );
		if ( text is null )
		{
			Tell( "blueprint.refuse.missing" );
			return;
		}

		copyField.Offer( text );
		Tell( "blueprint.browser.exported" );
	}

	void BeginMove()
	{
		CancelDelete();
		if ( selected is null ) return;
		moveFrom = folder;
		moving = selected;
		Open( folder );
	}

	void MoveHere()
	{
		if ( moving is null ) return;
		var reason = library.Move( moveFrom, moving, folder );
		if ( reason is not null ) { Tell( reason ); return; }
		var name = moving;
		moving = null;
		moveFrom = null;
		Select( name );
	}

	void CancelPicker()
	{
		importing = false;
		if ( moving is not null )
		{
			folder = moveFrom;
			selected = moving;
			moving = null;
			moveFrom = null;
		}
		list.ScrollOffset = Vector2.Zero;
		Refresh();
	}

	void BeginImport()
	{
		CancelDelete();
		importing = true;
		list.ScrollOffset = Vector2.Zero;
		Refresh();
	}

	void Import( string file )
	{
		var limit = tool.TransferMaxChars > 0 ? tool.TransferMaxChars : BlueprintPolicy.Current().MaxChars;
		var reason = library.Import( folder, file, limit );
		if ( reason is not null ) { Tell( reason ); return; }
		importing = false;
		list.ScrollOffset = Vector2.Zero;
		Select( BlueprintLibrary.CleanName( file.Substring( 0, file.Length - 4 ) ) );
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

/// <summary>
/// One thing a click in the browser does: an action, and the file or folder it is for.
/// </summary>
public sealed class BlueprintClick
{
	public string Action { get; set; }
	public string Value { get; set; }
}

/// <summary>
/// Scripts can't write to the clipboard. This takes keyboard focus and answers the player's Ctrl+C with
/// the text itself, so a large blueprint is never laid out on screen.
/// </summary>
public sealed class BlueprintCopyField : Panel
{
	string offered;
	Label hint;

	public void Offer( string text )
	{
		offered = text;
		hint ??= AddChild<Label>( "copy-hint" );
		hint.Text = "#blueprint.browser.copy_hint";
		AcceptsFocus = true;
		AddClass( "offering" );
		Focus();
	}

	/// <summary>
	/// What Ctrl+C takes while this has focus.
	/// </summary>
	public override string GetClipboardValue( bool cut ) => offered;
}
