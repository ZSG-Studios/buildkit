using Sandbox.UI;

/// <summary>
/// The Align tool's settings sheet: the construct list (with buttons to choose the action's source
/// and target, remove one, average the points or clear them all) above the tool's ordinary settings.
/// The list redraws itself when the constructs or the chosen slots change.
/// </summary>
public sealed class AlignConstructSheet : Panel
{
	AlignTool tool;
	Panel list;
	int shownHash;

	/// <summary>
	/// Builds the sheet for <paramref name="target"/> (the live tool or a preset draft).
	/// </summary>
	public void Bind( AlignTool target )
	{
		tool = target;
		AddClass( "align-sheet" );
		StyleSheet.Load( "/align/Client/AlignConstructSheet.scss" );

		var header = AddChild<Panel>( "align-header" );
		header.AddChild<Label>( "align-title" ).Text = "#align.sheet.constructs";
		AddButton( header, "#align.sheet.average", "functions", () => tool.AverageConstructs() );
		AddButton( header, "#align.sheet.clear", "delete_sweep", () => tool.ClearConstructs() );

		list = AddChild<Panel>( "align-list" );

		// Sandbox draws only the custom sheet for a tool that has one, so the [Property] rows go here.
		var settings = AddChild<UISheet>( "align-settings" );
		settings.Target = Game.TypeLibrary.GetSerializedObject( tool ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();

		Refresh();
	}

	public override void Tick()
	{
		base.Tick();

		if ( tool is null ) return;
		if ( Hash() != shownHash ) Refresh();
	}

	int Hash() => HashCode.Combine( tool.Constructs.Version, tool.SourceSlot, tool.TargetSlot, tool.Action );

	void Refresh()
	{
		shownHash = Hash();
		list.DeleteChildren( true );

		var items = tool.Constructs.Items;
		if ( items.Count == 0 )
		{
			list.AddChild<Label>( "align-empty" ).Text = "#align.sheet.empty";
			return;
		}

		var source = tool.SourceIndex();
		var target = tool.TargetIndex( source );
		for ( int i = 0; i < items.Count; i++ )
		{
			AddRow( i, items[i], i == source, i == target );
		}
	}

	void AddRow( int index, AlignConstruct construct, bool isSource, bool isTarget )
	{
		var slot = index + 1;
		var row = list.AddChild<Panel>( "align-row" );
		row.SetClass( "source", isSource );
		row.SetClass( "target", isTarget );
		row.SetClass( "gone", !construct.IsLive );

		row.AddChild<Label>( "align-slot" ).Text = slot.ToString();
		row.AddChild<Label>( "align-kind" ).Text = AlignConstructNames.Kind( construct.Kind );
		row.AddChild<Label>( "align-source" ).Text = AlignConstructNames.Pick( construct.Source );

		AddButton( row, "#align.sheet.use_source", "logout", () => tool.SourceSlot = slot ).SetClass( "active", isSource );
		AddButton( row, "#align.sheet.use_target", "login", () => tool.TargetSlot = slot ).SetClass( "active", isTarget );
		var remove = AddButton( row, "#align.sheet.remove", "close", () => tool.RemoveConstruct( index ) );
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
