using Sandbox.UI;

/// <summary>
/// The searchable component list in the Circuit spawn and gate tools' settings sheet: a search
/// box, then the entries grouped by category. Clicking an entry chooses it; the chosen entry
/// shows the accent border and a check (selection never changes a row's size).
/// </summary>
public sealed class CircuitCatalogSheet : Panel
{
	readonly CircuitSpawnTool tool;
	readonly TextEntry search;
	readonly Panel list;
	string shownSearch;
	string shownEntry;

	/// <summary>
	/// Makes the sheet for <paramref name="tool"/>.
	/// </summary>
	public CircuitCatalogSheet( CircuitSpawnTool tool )
	{
		this.tool = tool;
		AddClass( "circuit-catalog" );
		StyleSheet.Load( "/circuit/Client/CircuitCatalogSheet.scss" );

		search = AddChild<TextEntry>( "circuit-search" );
		search.Placeholder = "#circuit.sheet.search";
		list = AddChild<Panel>( "circuit-list" );
		Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the search text or the chosen entry changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();

		if ( search.Text != shownSearch || tool.Entry != shownEntry ) Rebuild();
	}

	void Rebuild()
	{
		shownSearch = search.Text;
		shownEntry = tool.Entry;
		list.DeleteChildren( true );

		string category = null;
		foreach ( var entry in tool.Choices.Where( x => x.Matches( shownSearch ) ) )
		{
			if ( entry.Category != category )
			{
				category = entry.Category;
				list.AddChild<Label>( "circuit-category" ).Text = category;
			}

			AddRow( entry );
		}
	}

	void AddRow( CircuitCatalogEntry entry )
	{
		var row = list.AddChild<Panel>( "circuit-row" );
		row.SetClass( "selected", entry.Id == tool.Entry );
		row.AddChild<IconPanel>( "circuit-icon" ).Text = entry.Icon;
		row.AddChild<Label>( "circuit-title" ).Text = entry.Title;
		row.AddChild<IconPanel>( "circuit-check" ).Text = "check";
		row.AddEventListener( "onclick", e =>
		{
			tool.Choose( entry.Id );
			e.StopPropagation();
		} );
	}
}
