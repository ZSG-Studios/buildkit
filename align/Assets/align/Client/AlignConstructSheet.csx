using Sandbox.UI;

/// <summary>
/// The Align tool's settings sheet: the construct list (with buttons to choose the action's source
/// and target, remove one, average the points or clear them all) above the tool's ordinary settings.
/// Slot changes update the existing rows. A lost anchor can change automatic picks without a list edit.
/// </summary>
public sealed class AlignConstructSheet : Panel
{
	AlignTool tool;
	Panel list;
	readonly List<Panel> rows = new();
	readonly List<UIButton> sourceButtons = new();
	readonly List<UIButton> targetButtons = new();
	readonly List<int> liveAnchors = new();
	int shownVersion;
	int sourceSlot;
	int targetSlot;
	AlignActionMode action;
	int selectedSource;
	int selectedTarget;

	/// <summary>
	/// Builds the sheet for <paramref name="target"/> (the live tool or a preset draft).
	/// </summary>
	public void Bind( AlignTool target )
	{
		tool = target;
		AddClass( "align-sheet" );
		Style.Width = Length.Percent( 100 );
		Style.FlexDirection = FlexDirection.Column;
		Style.FlexShrink = 0;
		// Older mounted sheets have no action row. Keep all three rows above the grid.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";
			.align-sheet {
				.align-header, .align-list, .align-row { flex-shrink: 0; }
				.align-header, .align-row, .align-actions { flex-wrap: wrap; }
				.align-title, .align-actions { width: 100%; }
				.align-header .button { flex-grow: 1; padding: 0 $hud-radius-sm; }
				.align-actions { flex-direction: row; gap: $hud-radius-sm; }
				.align-actions .button { flex-grow: 1; }
				.align-actions .button.icon-only { flex-grow: 0; }
				.align-row .align-source { white-space: normal; }
				// Keep the native 32% column and room for two lines within the standard row.
				UISheet.align-settings .sheet-row > .label {
					width: 31%;
					padding-right: 0;
					margin-right: 1%;
					min-width: 0;
					min-height: $ui-menu-control-height;
					justify-content: center;
					white-space: normal;
					text-overflow: clip;
				}
			}", true );
		StyleSheet.Load( "/align/Client/AlignConstructSheet.scss" );

		var header = AddChild<Panel>( "align-header" );
		header.AddChild<Label>( "align-title" ).Text = "#align.sheet.constructs";
		AddButton( header, "#align.sheet.average", "functions", () => tool.AverageConstructs() );
		AddButton( header, "#align.sheet.clear", "delete_sweep", () => tool.ClearConstructs() );

		list = AddChild<Panel>( "align-list" );

		// Sandbox draws only the custom sheet for a tool that has one, so the [Property] rows go here.
		AddChild<AlignOffsetPanel>().Bind( tool );
		var settings = AddChild<UISheet>( "align-settings" );
		var standard = new AlignStandardSettings( tool );
		settings.Target = Game.TypeLibrary.GetSerializedObject( standard )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();

		Refresh();
	}

	public override void Tick()
	{
		base.Tick();

		if ( tool is null ) return;
		if ( shownVersion != tool.Constructs.Version )
		{
			Refresh();
			return;
		}

		var changed = sourceSlot != tool.SourceSlot || targetSlot != tool.TargetSlot || action != tool.Action;
		for ( int i = liveAnchors.Count - 1; i >= 0; i-- )
		{
			var index = liveAnchors[i];
			if ( tool.Constructs.Items[index].IsLive ) continue;
			rows[index].SetClass( "gone", true );
			liveAnchors.RemoveAt( i );
			changed = true;
		}
		if ( changed ) SelectRows();
	}

	void SelectRows()
	{
		sourceSlot = tool.SourceSlot;
		targetSlot = tool.TargetSlot;
		action = tool.Action;
		var source = tool.SourceIndex();
		var target = tool.TargetIndex( source );
		if ( selectedSource != source )
		{
			Mark( selectedSource, "source", sourceButtons, false );
			Mark( source, "source", sourceButtons, true );
			selectedSource = source;
		}
		if ( selectedTarget != target )
		{
			Mark( selectedTarget, "target", targetButtons, false );
			Mark( target, "target", targetButtons, true );
			selectedTarget = target;
		}
	}

	void Mark( int index, string name, List<UIButton> buttons, bool active )
	{
		if ( index < 0 ) return;
		rows[index].SetClass( name, active );
		buttons[index].SetClass( "active", active );
	}

	void Refresh()
	{
		shownVersion = tool.Constructs.Version;
		list.DeleteChildren( true );
		rows.Clear();
		sourceButtons.Clear();
		targetButtons.Clear();
		liveAnchors.Clear();
		selectedSource = -1;
		selectedTarget = -1;

		var items = tool.Constructs.Items;
		if ( items.Count == 0 )
		{
			list.AddChild<Label>( "align-empty" ).Text = "#align.sheet.empty";
		}

		for ( int i = 0; i < items.Count; i++ ) AddRow( i, items[i] );
		SelectRows();
	}

	void AddRow( int index, AlignConstruct construct )
	{
		var slot = index + 1;
		var row = list.AddChild<Panel>( "align-row" );
		rows.Add( row );
		if ( !construct.IsLive ) row.SetClass( "gone", true );
		else if ( construct.Anchored ) liveAnchors.Add( index );

		row.AddChild<Label>( "align-slot" ).Text = slot.ToString();
		row.AddChild<Label>( "align-kind" ).Text = AlignConstructNames.Kind( construct.Kind );
		row.AddChild<Label>( "align-source" ).Text = AlignConstructNames.Pick( construct.Source );

		var actions = row.AddChild<Panel>( "align-actions" );
		sourceButtons.Add( AddButton( actions, "#align.sheet.use_source", "logout", () => tool.SourceSlot = slot ) );
		targetButtons.Add( AddButton( actions, "#align.sheet.use_target", "login", () => tool.TargetSlot = slot ) );
		var remove = AddButton( actions, "#align.sheet.remove", "close", () => tool.RemoveConstruct( index ) );
		remove.MakeIconOnly();

		// MakeIconOnly copies the label's resolved text (without the phrase's '#'), so give the tooltip the phrase itself.
		remove.Tooltip = "#align.sheet.remove";
	}

	/// <summary>
	/// A Sandbox-themed button with a phrase and an icon.
	/// </summary>
	static UIButton AddButton( Panel parent, string text, string icon, System.Action action )
	{
		var button = parent.AddChild<UIButton>();
		button.Text = text;
		button.Icon = icon;
		button.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			action();
			e.StopPropagation();
		} );
		return button;
	}
}
