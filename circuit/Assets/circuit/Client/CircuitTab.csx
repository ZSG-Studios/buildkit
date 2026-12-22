using Sandbox.UI;

[Title( "#circuit.tab.title" ), Icon( "cable" ), Order( -90 )]
public sealed class CircuitTab : Panel, IUtilityTab
{
	readonly Panel rail;
	readonly Panel list;
	readonly Panel entries;
	readonly Dictionary<string, Panel> rows = new();
	readonly Panel body;
	readonly TextEntry filter;
	readonly Label heading;
	string query;
	int catalogRevision;
	string pending;
	double expires;
	ToolMode shown;
	bool reopen;
	string selected;

	public CircuitTab()
	{
		AddClass( "tab" );
		AddClass( "circuit-tab" );
		// Keep the layout and native text contrast on peers without the addon stylesheet.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";
			@mixin component-theme
			{
				.circuit-tab {
					min-height: 0;
					min-width: 0;
					font-family: $body-font;
					font-size: $ui-settings-font;
					color: $ui-text;
					pointer-events: all;
					.ct-rail, .ct-pane, .ct-list, .ct-entries, .ct-body {
						min-width: 0;
						min-height: 0;
					}
					.ct-rail, .ct-body { gap: $hud-radius; }
					.ct-entries { gap: $hud-radius-sm; }
					.ct-pane, .ct-list, .ct-body { flex-basis: 0; }
					.ct-list, .ct-body { scrollbar-width: auto; scrollbar-gutter: stable; scrollbar-color: $color-accent $ui-well; }
					.ct-filter { @include ui-text-entry; min-height: $ui-menu-tab-height + $hud-radius-sm; min-width: 0; }
					.ct-rail { @include ui-sidebar; }
					.ct-pane { background-color: $ui-menu-body; color: $ui-text; }
					.ct-heading {
						@include ui-menu-window-header;
						background-color: transparent;
						height: auto;
						min-height: $ui-menu-title-height;
						padding: 8px $spawn-menu-content-inset;
						white-space: normal;
					}
					.ct-note { width: 100%; padding: 6px 8px; white-space: normal; flex-shrink: 0; }
					.ct-body { padding: $hud-radius $spawn-menu-content-inset; }
					&.ct-narrow .ct-rail { border-right: 0; border-bottom: 1px solid $ui-separator; }
					&.ct-narrow .ct-body { padding: $hud-radius $hud-radius-sm; }
					.ct-section {
						@include ui-sidebar-heading;
						flex-shrink: 0;
						padding: $hud-radius-sm $hud-radius;
						background-color: $ui-blue-soft;
						border-radius: $ui-menu-radius;
					}
					.ct-row {
						@include ui-sidebar-row;
						align-items: center;
						min-height: 36px;
						gap: $hud-radius;
						padding: 6px $hud-radius;
						.ct-icon { flex-shrink: 0; }
						.ct-names { min-width: 0; flex-basis: 0; gap: 3px; }
						.ct-name, .ct-match { width: 100%; white-space: normal; flex-shrink: 0; }
						.ct-match { color: $color-accent; }
						&.voice-pending, &.voice-pending:hover {
							cursor: default;
							background-color: transparent;
							opacity: 0.55;
							.ct-icon, .ct-name { color: $ui-text-label; }
						}
						&.selected {
							@include ui-selected( $ui-catalog-selected-bg );
							.ct-name, .ct-icon, .ct-match { color: $ui-selected-text; }
						}
					}
				}
			}
			@import ""/UI/Theme/Apply.scss"";", true );
		StyleSheet.Load( "/circuit/Client/CircuitTab.scss" );
		Style.Width = Length.Percent( 100 );
		Style.Height = Length.Percent( 100 );
		Style.FlexDirection = FlexDirection.Row;
		Style.PointerEvents = PointerEvents.All;
		rail = AddChild<Panel>( "ct-rail" );
		rail.Style.FlexDirection = FlexDirection.Column;
		rail.Style.FlexShrink = 0;
		rail.Style.Width = Length.Percent( 34 );
		filter = rail.AddChild<TextEntry>( "ct-filter" );
		filter.Style.Width = Length.Percent( 100 );
		filter.Style.FlexShrink = 0;
		filter.Placeholder = CircuitSheetPhrase.Resolve( "#circuit.tab.search" );
		filter.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.tab.tip_search" );
		list = Scroller( rail, "ct-list" );
		// A single, non-shrinking column gives the scroll view a stable first child.
		entries = list.AddChild<Panel>( "ct-entries" );
		entries.Style.FlexDirection = FlexDirection.Column;
		entries.Style.Width = Length.Percent( 100 );
		entries.Style.FlexShrink = 0;
		var pane = AddChild<Panel>( "ct-pane" );
		pane.Style.FlexDirection = FlexDirection.Column;
		pane.Style.FlexGrow = 1;
		heading = pane.AddChild<Label>( "ct-heading" );
		body = Scroller( pane, "ct-body" );
		ShowPrompt();
		BuildList();
	}

	static Panel Scroller( Panel parent, string name )
	{
		var panel = parent.AddChild<Panel>( name );
		panel.Style.FlexDirection = FlexDirection.Column;
		panel.Style.FlexGrow = 1;
		panel.Style.Width = Length.Percent( 100 );
		panel.Style.Height = Length.Percent( 0 );
		panel.Style.OverflowX = OverflowMode.Hidden;
		panel.Style.OverflowY = OverflowMode.Scroll;
		panel.Style.PointerEvents = PointerEvents.All;
		return panel;
	}

	void ShowPrompt()
	{
		CircuitSheetPhrase.Set( heading, "#circuit.tab.title" );
		CircuitSheetPhrase.Set( body.AddChild<Label>( "ct-note" ), "#circuit.tab.choose" );
	}

	public static bool Available( string id ) =>
		(id == "circuit_spawn" || id == "circuit_gate" || id == "circuit_wire" ||
			(id == "circuit_chip" && !CircuitCatalog.IsExcluded( "chip" )) || id == "circuit_door") && Game.TypeLibrary.GetType<ToolMode>( id ) is not null;

	void BuildList()
	{
		catalogRevision = CircuitExtensions.Revision();
		query = filter.Text ?? "";
		rows.Clear();
		entries.DeleteChildren( true );
		var term = query.Trim().ToLowerInvariant();
		if ( term == "component" || term == "components" ) AddEntries( false, "" );
		else if ( term == "gate" || term == "gates" ) AddEntries( true, "" );
		else
		{
			AddTool( "circuit_wire", "#circuit.tool.wire.name", "cable" );
			AddTool( "circuit_chip", "#circuit.chip.tool.name", "developer_board" );
			AddTool( "circuit_door", "#circuit.tool.door.name", "door_front" );
			AddEntries( false, query );
			AddEntries( true, query );
		}
		if ( entries.ChildrenCount == 0 ) CircuitSheetPhrase.Set( entries.AddChild<Label>( "ct-note" ), "#circuit.tab.empty" );
		SetSelected( selected, true );
		list.ScrollOffset = Vector2.Zero;
	}

	void SetSelected( string key, bool active )
	{
		if ( key is not null && rows.TryGetValue( CircuitMenu.Family( key ), out var row ) )
			row.SetClass( "selected", active && !row.HasClass( "voice-pending" ) );
	}

	void AddEntries( bool gates, string search )
	{
		var id = gates ? "circuit_gate" : "circuit_spawn";
		if ( !Available( id ) ) return;
		string section = null;
		foreach ( var part in CircuitCatalog.All() )
		{
			if ( part.IsGate != gates || !CircuitCatalogSheet.Listed( part, search ) ) continue;
			if ( part.Category != section )
			{
				section = part.Category;
				CircuitCatalogSheet.Caption( entries.AddChild<Label>( "ct-section" ), section );
			}
			AddRow( id, part.Title, part.Icon, part.Id );
		}
	}

	void AddTool( string id, string title, string icon )
	{
		if ( !Available( id ) ) return;
		var term = query.Trim();
		if ( id == "circuit_door" && CircuitCatalogSheet.FadingQuery( term ) )
		{
			AddRow( id, "#circuit.discover.fade", icon, "control.fading_door" );
			return;
		}
		if ( term.Length > 0 && !CircuitSheetPhrase.Resolve( title ).Contains( term, StringComparison.OrdinalIgnoreCase )
			&& !id.Replace( "_", " " ).Contains( term, StringComparison.OrdinalIgnoreCase )
			&& !(id == "circuit_chip" && CircuitCatalog.Find( "chip" )?.Matches( term ) == true)
			&& !(id == "circuit_wire" && "inspect pin unpin follow aim".Contains( term, StringComparison.OrdinalIgnoreCase )) ) return;
		AddRow( id, title, icon, null );
	}

	void AddRow( string id, string title, string icon, string entry )
	{
		var revision = catalogRevision;
		var row = entries.AddChild<Panel>( "ct-row" );
		row.Style.Width = Length.Percent( 100 );
		row.Style.FlexShrink = 0;
		row.Style.PointerEvents = PointerEvents.All;
		row.AddClass( entry is null ? "ct-tool" : "ct-entry" );
		rows[entry ?? title] = row;
		row.AddChild<IconPanel>( "ct-icon" ).Text = icon;
		var hint = entry == "sensor.gps" ? CircuitCatalogSheet.MotionHint( query ) : null;
		var names = row.AddChild<Panel>( "ct-names" );
		names.Style.FlexDirection = FlexDirection.Column;
		names.Style.FlexGrow = 1;
		CircuitCatalogSheet.Caption( names.AddChild<Label>( "ct-name" ), title );
		if ( hint is not null ) CircuitSheetPhrase.Set( names.AddChild<Label>( "ct-match" ), hint );
		if ( CircuitCatalogSheet.MarkPending( row, entry ) ) return;
		row.Tooltip = id switch
		{
			"circuit_wire" => CircuitSheetPhrase.Resolve( "#circuit.tool.wire.description" ),
			"circuit_chip" => CircuitSheetPhrase.Resolve( "#circuit.chip.tool.description" ),
			"circuit_door" when entry != "control.fading_door" => CircuitSheetPhrase.Resolve( "#circuit.door.snap_hint" ),
			_ => CircuitSheetPhrase.Resolve( "#circuit.tab.choose" )
		};
		row.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( revision == CircuitExtensions.Revision() ) Equip( id, entry );
		} );
	}

	void Equip( string id, string entry )
	{
		var player = Player.FindLocalPlayer();
		var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
		if ( !inventory.IsValid() || !Available( id ) ) return;
		pending = entry;
		expires = Time.NowDouble + 2;
		if ( entry == "control.fading_door" ) CircuitCatalogSheet.SelectFade();
		else inventory.SetToolMode( id );
	}

	// The spawn menu can hide its wrapper without changing this tab's display mode.
	// Standalone settings hosts have no menu wrapper.
	bool MenuVisible()
	{
		for ( var panel = Parent; panel != null; panel = panel.Parent )
		{
			if ( !panel.IsVisible ) return false;
			if ( panel.HasClass( "menu-wrapper" ) && panel.Parent != null )
				return panel.Parent.HasClass( "open" );
		}
		return true;
	}

	public override void Tick()
	{
		base.Tick();
		var visible = IsVisible && MenuVisible();
		if ( !visible ) reopen = true;
		if ( !visible && pending is null ) return;
		if ( catalogRevision != CircuitExtensions.Revision() )
		{
			pending = null;
			reopen = true;
			BuildList();
		}
		var player = Player.FindLocalPlayer();
		var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
		var gun = inventory.IsValid() ? inventory.ActiveWeapon as Toolgun : null;
		var mode = gun.IsValid() ? gun.GetCurrentMode() : null;
		var title = ToolTitle( mode );
		if ( title is null ) mode = null;

		var place = mode is CircuitSpawnTool spawn ? spawn.Place : (mode as CircuitGateTool)?.Place;
		// The host may switch the active weapon after the click. Apply a choice only
		// to its own mode, even if the menu closes before that update arrives.
		if ( pending is not null )
		{
			if ( Time.NowDouble > expires || !inventory.IsValid() ) pending = null;
			else if ( pending == "control.fading_door" )
			{
				if ( mode is CircuitDoorTool door )
				{
					door.Fading = true;
					pending = null;
				}
			}
			else if ( place is not null && place.Offers( pending ) )
			{
				if ( CircuitMenu.Family( place.Entry ) != pending || CircuitVoice.Disabled( place.Entry ) ) place.Choose( pending );
				pending = null;
			}
		}

		if ( !visible ) return;
		// Stack the panes when a one-third rail would be less than five controls wide.
		// Measure the whole tab, not the changing rail, to keep the breakpoint stable.
		if ( Box.Rect.Width > 0 && filter.Box.Rect.Height > 0 )
		{
			var narrow = Box.Rect.Width < filter.Box.Rect.Height * 15;
			if ( HasClass( "ct-narrow" ) != narrow )
			{
				SetClass( "ct-narrow", narrow );
				Style.FlexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
				rail.Style.Width = Length.Percent( narrow ? 100 : 34 );
				rail.Style.Height = Length.Percent( narrow ? 40 : 100 );
			}
		}
		if ( (filter.Text ?? "") != query ) BuildList();
		var key = place is not null ? place.Entry :
			mode is CircuitDoorTool activeDoor && activeDoor.Fading ? "control.fading_door" : title;
		var same = mode == shown && key == selected;
		if ( same && !reopen && body.ChildrenCount > 0 ) return;
		reopen = false;
		shown = mode;
		if ( selected != key )
		{
			SetSelected( selected, false );
			selected = key;
			SetSelected( selected, true );
		}
		body.DeleteChildren( true );
		body.ScrollOffset = Vector2.Zero;
		if ( place is not null && place.Chosen is not null && CircuitMenu.Visible( CircuitMenu.Family( place.Entry ) ) )
		{
			CircuitCatalogSheet.Caption( heading, CircuitCatalog.Find( CircuitMenu.Family( place.Entry ) ).Title );
			body.AddChild( new CircuitCatalogSheet( place, true ) );
		}
		else if ( title is not null && mode is ICustomSettingsSheet sheet )
		{
			CircuitSheetPhrase.Set( heading, title );
			sheet.BuildSettingsSheet( body );
		}
		else ShowPrompt();
	}

	static string ToolTitle( ToolMode mode )
	{
		if ( !mode.IsValid() ) return null;
		if ( mode is CircuitSpawnTool ) return "#circuit.tool.spawn.name";
		if ( mode is CircuitGateTool ) return "#circuit.tool.gate.name";
		if ( mode is CircuitDoorTool ) return "#circuit.tool.door.name";
		if ( mode is CircuitWireTool ) return "#circuit.tool.wire.name";
		if ( mode is CircuitChipTool && !CircuitCatalog.IsExcluded( "chip" ) ) return "#circuit.chip.tool.name";
		return null;
	}
}
