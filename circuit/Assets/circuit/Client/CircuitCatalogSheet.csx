using Sandbox.UI;

/// <summary>
/// The searchable component list in the Circuit Component and Gate tools' settings sheet: a search
/// box, then the entries grouped by category. Clicking an entry chooses it; the chosen entry shows
/// the accent border and a check (selection never changes a row's size). It reads the shared
/// <see cref="CircuitPlacer"/> each tool owns, so both tools show exactly their own offer.
/// </summary>
public sealed class CircuitCatalogSheet : Panel
{
	readonly CircuitPlacer place;
	readonly TextEntry search;
	readonly Panel list;
	string shownSearch;
	string shownEntry;

	/// <summary>
	/// Makes the sheet for the placer <paramref name="place"/> belongs to.
	/// </summary>
	public CircuitCatalogSheet( CircuitPlacer place )
	{
		this.place = place;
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

		if ( search.Text != shownSearch || place.Entry != shownEntry ) Rebuild();
	}

	void Rebuild()
	{
		if ( search.Text != shownSearch ) list.ScrollOffset = Vector2.Zero;
		shownSearch = search.Text;
		shownEntry = place.Entry;
		list.DeleteChildren( true );

		string category = null;
		foreach ( var entry in place.Choices.Where( x => x.Matches( shownSearch ) ) )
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
		row.SetClass( "selected", entry.Id == place.Entry );
		row.AddChild<IconPanel>( "circuit-icon" ).Text = entry.Icon;
		row.AddChild<Label>( "circuit-title" ).Text = entry.Title;
		row.AddChild<IconPanel>( "circuit-check" ).Text = "check";
		row.AddEventListener( "onclick", e =>
		{
			place.Choose( entry.Id );
			e.StopPropagation();
		} );
	}
}
