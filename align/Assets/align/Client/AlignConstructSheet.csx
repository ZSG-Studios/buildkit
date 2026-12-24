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
	readonly List<UIButton> choices = new();
	readonly List<AlignActionMode> modes = new();
	readonly List<UIButton> removeButtons = new();
	UIButton averageButton;
	UIButton clearButton;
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
				.align-header .button { flex-grow: 1; padding: 0 8px; gap: $hud-radius-sm; }
				.align-actions { flex-direction: row; gap: $hud-radius-sm; }
				.align-actions .button { flex-grow: 1; padding: 0 8px; gap: $hud-radius-sm; }
				.align-actions .button.icon-only { flex-grow: 0; padding: 0; }
				.align-row .align-source, .align-empty { white-space: normal; min-width: 0; }
				.align-list { flex-direction: column; gap: $hud-radius-sm; margin-bottom: $ui-section-gap; }
				.align-empty { width: 100%; padding: $hud-radius-sm 8px; flex-shrink: 0; }
				.align-row { padding: $hud-radius-sm; gap: $hud-radius-sm; }
				.align-header { gap: $hud-radius-sm; margin-bottom: $hud-radius-sm; }
				// On narrow sheets the control wraps below the label.
				UISheet.align-settings .sheet-row {
					flex-wrap: wrap;
					padding: 2px 0;
					gap: 4px;
					> .label {
						width: 32%;
						min-width: 104px;
						padding-right: 0;
						white-space: normal;
						text-overflow: clip;
					}
					> .control { flex-basis: 140px; }
				}
			}", true );
		StyleSheet.Load( "/align/Client/AlignConstructSheet.scss" );

		var header = AddChild<Panel>( "align-header" );
		header.AddChild<Label>( "align-title" ).Text = "#align.sheet.constructs";
		averageButton = AddButton( header, "#align.sheet.average", "functions" );
		averageButton.Tooltip = "#align.tip.average";
		clearButton = AddButton( header, "#align.sheet.clear", "delete_sweep" );
		clearButton.Tooltip = "#align.tip.clear";

		list = AddChild<Panel>( "align-list" );

		// The native enum editor always lists every value. Only replace it for restricted games.
		var filtered = false;
		for ( int i = 0; i <= (int)AlignActionMode.NudgeRotate; i++ )
			if ( !AlignActionRequest.Permitted( (AlignActionMode)i ) ) filtered = true;
		if ( filtered )
		{
			var options = AddChild<Panel>( "align-header" );
			options.AddChild<Label>( "align-title" ).Text = "#align.setting.action";
			for ( int i = 0; i <= (int)AlignActionMode.NudgeRotate; i++ )
				AddChoice( options, (AlignActionMode)i );
			if ( choices.Count == 0 ) options.AddChild<Label>().Text = "#align.refuse.unavailable";
		}

		// Sandbox draws only the custom sheet for a tool that has one, so the [Property] rows go here.
		AddChild<AlignOffsetPanel>().Bind( tool );
		var settings = AddChild<UISheet>( "align-settings" );
		var standard = new AlignStandardSettings( tool );
		var fields = Game.TypeLibrary.GetSerializedObject( standard )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
		// Scripts cannot read property names. Action is the second field in
		// AlignStandardSettings, after PickMode. Only replace that native dropdown.
		if ( filtered && fields.Count == 13 ) fields.RemoveAt( 1 );
		settings.Target = fields;

		Refresh();
	}

	void AddChoice( Panel options, AlignActionMode mode )
	{
		if ( !AlignActionRequest.Permitted( mode ) ) return;
		var key = mode == AlignActionMode.AlignLines ? "align" : AlignActionRequest.Item( mode );
		modes.Add( mode );
		var button = AddButton( options, "#align.action." + key, "" );
		button.AddClass( "align-choice" );
		choices.Add( button );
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
		for ( int i = 0; i < choices.Count; i++ ) choices[i].SetClass( "active", modes[i] == action );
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
		removeButtons.Clear();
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
		sourceButtons.Add( AddButton( actions, "#align.sheet.use_source", "logout" ) );
		targetButtons.Add( AddButton( actions, "#align.sheet.use_target", "login" ) );
		var remove = AddButton( actions, "#align.sheet.remove", "close" );
		removeButtons.Add( remove );
		remove.MakeIconOnly();

		// MakeIconOnly copies the label's resolved text (without the phrase's '#'), so give the tooltip the phrase itself.
		remove.Tooltip = "#align.sheet.remove";
	}

	/// <summary>
	/// A Sandbox-themed button with a phrase and an icon.
	/// </summary>
	static UIButton AddButton( Panel parent, string text, string icon )
	{
		var button = parent.AddChild<UIButton>();
		button.Text = text;
		if ( text == "#align.sheet.use_source" ) button.Tooltip = "#align.tip.from";
		if ( text == "#align.sheet.use_target" ) button.Tooltip = "#align.tip.to";
		button.Icon = icon;
		return button;
	}

	// An override, not listeners: the engine keeps no delegate of ours, so a script reload breaks nothing.
	protected override void OnEvent( PanelEvent e )
	{
		if ( e.Is( "onclick" ) && Click( e.Target ) )
		{
			e.StopPropagation();
			return;
		}

		base.OnEvent( e );
	}

	bool Click( Panel target )
	{
		for ( var panel = target; panel is not null && panel != this; panel = panel.Parent )
		{
			if ( panel is not UIButton button ) continue;

			int i;
			if ( button == averageButton ) tool.AverageConstructs();
			else if ( button == clearButton ) tool.ClearConstructs();
			else if ( (i = choices.IndexOf( button )) >= 0 )
			{
				if ( AlignActionRequest.Permitted( modes[i] ) ) tool.Action = modes[i];
			}
			else if ( (i = sourceButtons.IndexOf( button )) >= 0 ) tool.SourceSlot = i + 1;
			else if ( (i = targetButtons.IndexOf( button )) >= 0 ) tool.TargetSlot = i + 1;
			else if ( (i = removeButtons.IndexOf( button )) >= 0 ) tool.RemoveConstruct( i );
			else return false;

			return true;
		}

		return false;
	}
}
