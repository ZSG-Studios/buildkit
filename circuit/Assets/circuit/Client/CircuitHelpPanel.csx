using Sandbox.UI;

/// <summary>
/// The full Circuit guide: categories, search, a page per part with every port, examples, and the
/// key that opens it. One local panel; nothing is networked. Lists and the page are rebuilt only when
/// the player changes something, so the search box keeps its focus.
/// </summary>
public sealed class CircuitHelpPanel : Panel
{
	// The one open guide, and the last page read. Scripts allow no mutable static fields.
	static readonly List<CircuitHelpPanel> open = new();
	static readonly List<string> lastRead = new();

	GameObject holder;
	TextEntry search;
	Panel categories;
	Panel parts;
	Panel page;
	UIButton keyButton;
	string category;
	string selected;
	string shownSearch;
	bool capturing;
	string captured;
	RealTimeSince sinceCapture;
	// The aimed part the guide was opened on: its page shows the ports it really has.
	CircuitComponent live;
	string aimedPort;
	bool aimedInput;
	Panel aimedRow;
	int scrollTries;

	public static CircuitHelpPanel Current() => open.Count > 0 && open[0].IsValid() ? open[0] : null;
	public static bool IsOpen() => Current() is not null;
	public string Selected => selected;
	public string Category => category;

	public static void Toggle()
	{
		if ( IsOpen() ) Current().Close();
		else Open( null );
	}

	/// <summary>
	/// Opens the guide on a part in the world, scrolled to <paramref name="port"/> when given. No part
	/// opens the start page.
	/// </summary>
	public static void OpenAt( CircuitComponent part, CircuitPort port )
	{
		var start = CircuitHelpData.Items().FirstOrDefault()?.Id;
		Open( start );
		if ( part.IsValid() ) Current()?.Show( part, port );
	}

	void Show( CircuitComponent part, CircuitPort port )
	{
		live = part;
		aimedPort = port?.Id;
		aimedInput = port?.IsInput ?? false;
		selected = part.CatalogId ?? "";
		foreach ( var row in parts.Children ) row.SetClass( "selected", (row.UserData as string) == selected );
		BuildPage();
		page.ScrollOffset = 0;
	}

	/// <summary>The row of the aimed port, when the guide was opened on one.</summary>
	public Panel AimedRow => aimedRow;

	/// <summary>The Guide button on a tool's settings page, for one part.</summary>
	public static void AddButton( Panel body, string partId ) => Link( body ).Part = partId;

	/// <summary>The same, for the part a placement tool has chosen when it is pressed.</summary>
	public static void AddButton( Panel body, CircuitPlacer place ) => Link( body ).Place = place;

	public static void AddButton( Panel body, CircuitDoorTool door ) => Link( body ).Door = door;

	static CircuitGuideLink Link( Panel body )
	{
		// Laid out and coloured like the Wire sheet's choice rows. Parsed here, as a guest can have
		// the script without the addon's stylesheet.
		var button = body.AddChild<CircuitGuideLink>( "circuit-guide-button" );
		button.StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";

			@mixin component-theme
			{
				.circuit-guide-button {
					flex-direction: row;
					align-items: center;
					justify-content: center;
					gap: 8px;
					width: 100%;
					min-height: $ui-menu-control-height;
					flex-shrink: 0;
					padding: $hud-radius-sm;
					border: 1px solid transparent;
					border-radius: $ui-menu-radius;
					background-color: $ui-well;
					font-size: $ui-settings-font;
					color: $ui-text-strong;
					pointer-events: all;
					cursor: pointer;
					&:hover { background-color: $ui-hover-fill; }
				}
			}

			@import ""/UI/Theme/Apply.scss"";
		", true );
		button.AddChild<IconPanel>().Text = "help";
		CircuitSheetPhrase.Set( button.AddChild<Label>(), "#circuit.help.full_guide" );
		return button;
	}

	/// <summary>Opens the guide, on <paramref name="partId"/>'s page when given.</summary>
	public static void Open( string partId )
	{
		if ( !Game.ActiveScene.IsValid() || !Game.ActiveScene.Camera.IsValid() ) return;
		if ( IsOpen() )
		{
			if ( CircuitHelpData.Exists( partId ) ) Current().Select( partId );
			return;
		}
		var go = new GameObject( false, "circuit_help_guide" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.NetworkMode = NetworkMode.Never;
		try
		{
			var screen = go.AddComponent<ScreenPanel>();
			screen.ZIndex = 105;
			go.Enabled = true;
			var panel = screen.GetPanel().AddChild<CircuitHelpPanel>();
			panel.holder = go;
			open.Clear();
			open.Add( panel );
			panel.Build( CircuitHelpData.Exists( partId ) ? partId : lastRead.FirstOrDefault() );
		}
		catch
		{
			go.Destroy();
			throw;
		}
	}

	void Build( string partId )
	{
		AddClass( "circuit-help" );
		StyleSheet.Load( "/circuit/Client/CircuitHelpPanel.scss" );
		var card = AddChild<Panel>( "help-card" );

		var header = card.AddChild<Panel>( "help-header" );
		header.AddChild<Label>( "help-title" ).Text = "#circuit.help.title";
		search = header.AddChild<TextEntry>( "help-search" );
		search.Placeholder = "#circuit.help.search";
		keyButton = Button( header, "help-key", null );
		ShowKey();
		Button( header, "help-close", "×" );

		var body = card.AddChild<Panel>( "help-body" );
		categories = body.AddChild<Panel>( "help-categories" );
		parts = body.AddChild<Panel>( "help-parts" );
		page = body.AddChild<Panel>( "help-page" );

		AcceptsFocus = true;

		selected = CircuitHelpData.Exists( partId ) ? partId : CircuitHelpData.Items().FirstOrDefault()?.Id;
		shownSearch = "";
		BuildCategories();
		BuildParts();
		BuildPage();
		Focus();
	}

	static UIButton Button( Panel parent, string classes, string text, string id = null )
	{
		var button = parent.AddChild<UIButton>( classes );
		if ( text is not null ) button.Text = text;
		button.UserData = id;
		return button;
	}

	// No delegate goes to the engine anywhere in the guide: one dies on a script reload. A button's click
	// bubbles up to here, and its class says what it does.
	protected override void OnClick( MousePanelEvent e )
	{
		e.StopPropagation();
		for ( var at = e.Target; at is not null && at != this; at = at.Parent )
		{
			if ( at.HasClass( "help-key" ) ) Capture();
			else if ( at.HasClass( "help-close" ) ) Close();
			else if ( at.HasClass( "help-category" ) ) Pick( at.UserData as string );
			else if ( at.HasClass( "help-part" ) ) Select( at.UserData as string );
			else if ( at.HasClass( "help-spawn" ) )
			{
				var id = at.UserData as string;
				Close();
				CircuitExamples.Spawn( id );
			}
			else continue;
			return;
		}
	}

	protected override void OnEscape( PanelEvent e )
	{
		e.StopPropagation();
		Close();
	}

	void BuildCategories()
	{
		categories.DeleteChildren( true );
		AddCategory( null, "#circuit.help.all" );
		foreach ( var name in CircuitHelpData.Items().Select( x => x.Category ).Distinct() )
			AddCategory( name, name );
	}

	void AddCategory( string name, string title )
	{
		var row = Button( categories, "help-row help-category", title, name );
		row.SetClass( "selected", category == name );
	}

	public void Pick( string name )
	{
		category = name;
		foreach ( var row in categories.Children ) row.SetClass( "selected", (row.UserData as string) == name );
		BuildParts();
		parts.ScrollOffset = 0;
	}

	public IEnumerable<CircuitHelpItem> Listed() => CircuitHelpData.Items()
		.Where( x => (category is null || x.Category == category) && CircuitHelpData.Matches( x, search.Text ) );

	void BuildParts()
	{
		parts.DeleteChildren( true );
		foreach ( var entry in Listed() )
		{
			var row = Button( parts, "help-row help-part", entry.Title, entry.Id );
			row.Icon = entry.Icon;
			row.SetClass( "selected", entry.Id == selected );
		}
		if ( parts.ChildrenCount == 0 ) parts.AddChild<Label>( "help-empty" ).Text = "#circuit.help.none";
	}

	public void Select( string id )
	{
		if ( !CircuitHelpData.Exists( id ) ) return;
		selected = id;
		aimedPort = null;
		lastRead.Clear();
		lastRead.Add( id );
		foreach ( var row in parts.Children ) row.SetClass( "selected", (row.UserData as string) == id );
		BuildPage();
		page.ScrollOffset = 0;
	}

	static Label Line( Panel parent, string classes, string text )
	{
		if ( string.IsNullOrEmpty( text ) ) return null;
		// The engine scrolls a label's parent to it when the label is first laid out, which opened long
		// pages near the bottom. So a label on the page sits in a wrapper, which cannot scroll.
		var host = parent.HasClass( "help-page" ) ? parent.AddChild<Panel>( "help-line" ) : parent;
		var label = host.AddChild<Label>( classes );
		label.Text = text;
		return label;
	}

	void BuildPage()
	{
		page.DeleteChildren( true );
		aimedRow = null;
		if ( selected is null ) return;
		var data = live.IsValid() && (live.CatalogId ?? "") == selected ? CircuitHelpData.Live( live ) : CircuitHelpData.Page( selected );
		var heading = page.AddChild<Panel>( "help-heading" );
		heading.AddChild<Label>( "help-icon" ).Text = data.Icon;
		Line( heading, "help-name", data.Title );
		Line( page, "help-group", data.Category );
		Line( page, "help-summary", data.Summary );
		if ( data.Topic ) return;
		Ports( "#circuit.help.inputs", data.Inputs, true );
		Ports( "#circuit.help.outputs", data.Outputs, false );
		Examples( data );
	}

	void Ports( string title, List<CircuitHelpPortView> ports, bool input )
	{
		Line( page, "help-section", title );
		if ( ports.Count == 0 )
		{
			Line( page, "help-empty", "#circuit.help.no_ports" );
			return;
		}
		foreach ( var port in ports )
		{
			var row = page.AddChild<Panel>( "help-port" );
			row.UserData = port.Id;
			if ( input == aimedInput && string.Equals( port.Id, aimedPort, System.StringComparison.OrdinalIgnoreCase ) )
			{
				row.AddClass( "aimed" );
				aimedRow = row;
				scrollTries = 30;
			}
			var top = row.AddChild<Panel>( "help-port-top" );
			Line( top, "help-port-id", port.Id );
			Line( top, "help-port-kind", port.Kind );
			Line( row, "help-port-text", port.Text );
			Fact( row, "#circuit.help.range", port.Range );
			Fact( row, "#circuit.help.default", port.Default );
		}
	}

	static void Fact( Panel row, string title, string value )
	{
		if ( string.IsNullOrEmpty( value ) ) return;
		var line = row.AddChild<Panel>( "help-fact" );
		Line( line, "help-fact-name", title );
		Line( line, "help-fact-value", value );
	}

	void Examples( CircuitHelpPageView data )
	{
		if ( data.Examples.Count == 0 ) return;
		Line( page, "help-section", "#circuit.help.examples" );
		foreach ( var example in data.Examples )
		{
			var card = page.AddChild<Panel>( "help-example" );
			Line( card, "help-port-id", example.Title );
			Line( card, "help-port-text", example.Text );
			if ( example.Id is not null ) Button( card, "help-spawn", "#circuit.help.spawn", example.Id ).Icon = "add_box";
		}
	}

	void ShowKey()
	{
		keyButton.Text = capturing ? CircuitSheetPhrase.Resolve( "#circuit.help.press_key" ) : CircuitHelpKey.Name();
		keyButton.Icon = "keyboard";
		keyButton.Tooltip = CircuitHelpKey.FromGame() ? "" : "#circuit.help.rebind";
		keyButton.SetClass( "capturing", capturing );
	}

	void Capture()
	{
		if ( capturing || CircuitHelpKey.FromGame() ) return;
		capturing = true;
		ShowKey();
		Focus();
	}

	/// <summary>The next key pressed while capturing becomes the guide key.</summary>
	public override void OnButtonTyped( ButtonEvent e )
	{
		if ( !capturing )
		{
			base.OnButtonTyped( e );
			return;
		}
		capturing = false;
		if ( CircuitHelpKey.Rebind( e.Button ) )
		{
			// Its typed character follows and would close the guide at once.
			captured = e.Button;
			sinceCapture = 0;
		}
		ShowKey();
	}

	public override bool WantsMouseInput() => true;

	/// <summary>
	/// The open guide holds the keyboard, so the game never sees its key: close it from here. The focused
	/// panel is sent the typed character, so this covers letter and number keys; Escape and × always work.
	/// </summary>
	public override void OnKeyTyped( char k, KeyboardModifiers modifiers )
	{
		if ( captured is not null && sinceCapture < 0.25f && string.Equals( k.ToString(), captured, System.StringComparison.OrdinalIgnoreCase ) )
		{
			captured = null;
			return;
		}
		if ( TypingSearch || capturing || !string.Equals( k.ToString(), CircuitHelpKey.Current(), System.StringComparison.OrdinalIgnoreCase ) )
		{
			base.OnKeyTyped( k, modifiers );
			return;
		}
		Close();
	}
	public override void Tick()
	{
		base.Tick();
		ScrollToAimed();
		// Going to the search box gives up on a new key.
		if ( capturing && TypingSearch )
		{
			capturing = false;
			ShowKey();
		}
		if ( search is null || search.Text == shownSearch ) return;
		shownSearch = search.Text;
		BuildParts();
		parts.ScrollOffset = 0;
		// A search that leaves the open page out moves to the first part it found.
		var found = Listed().ToList();
		if ( found.Count > 0 && found.All( x => x.Id != selected ) ) Select( found[0].Id );
	}

	// Rows have no size until laid out, so this asks again for a few frames until the row is in view.
	void ScrollToAimed()
	{
		if ( scrollTries <= 0 || !aimedRow.IsValid() ) return;
		var row = aimedRow.Box.Rect;
		var view = page.Box.Rect;
		if ( row.Height <= 0 ) return;
		scrollTries = row.Top >= view.Top && row.Bottom <= view.Bottom ? 0 : scrollTries - 1;
		if ( scrollTries > 0 ) page.ScrollIntoView( row );
	}

	/// <summary>The hotkey closes the guide, except while the player is typing in the search box.</summary>
	public bool TypingSearch => search.IsValid() && search.HasFocus;
	public bool Capturing => capturing;

	public void Close()
	{
		open.Remove( this );
		if ( holder.IsValid() && !holder.IsDestroyed ) holder.Destroy();
	}

	public override void OnDeleted()
	{
		open.Remove( this );
		base.OnDeleted();
	}
}

/// <summary>The Guide button on a tool's settings page.</summary>
public sealed class CircuitGuideLink : Panel
{
	public string Part;
	public CircuitPlacer Place;
	public CircuitDoorTool Door;

	public CircuitGuideLink() => ElementName = "panel";

	protected override void OnClick( MousePanelEvent e )
	{
		e.StopPropagation();
		CircuitHelpPanel.Open( Place is not null ? Place.Entry :
			Door is not null ? (Door.Fading ? "control.fading_door" : CircuitHelpData.Door) : Part );
	}
}
