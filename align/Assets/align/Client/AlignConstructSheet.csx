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
		header.AddChild( new Button( "#align.sheet.average", "functions", () => tool.AverageConstructs() ) );
		header.AddChild( new Button( "#align.sheet.clear", "delete_sweep", () => tool.ClearConstructs() ) );

		list = AddChild<Panel>( "align-list" );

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

		var useSource = row.AddChild( new Button( "#align.sheet.use_source", "logout", () => tool.SourceSlot = slot ) );
		useSource.SetClass( "active", isSource );
		var useTarget = row.AddChild( new Button( "#align.sheet.use_target", "login", () => tool.TargetSlot = slot ) );
		useTarget.SetClass( "active", isTarget );
		row.AddChild( new Button( null, "close", () => tool.RemoveConstruct( index ) ) );
	}
}
