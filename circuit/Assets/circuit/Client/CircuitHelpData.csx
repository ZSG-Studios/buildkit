/// <summary>One port as the guide and the tooltips show it. Text members may be "#circuit." phrases.</summary>
public sealed class CircuitHelpPortView
{
	public string Id;
	public string Kind;
	public string Text;
	public string Range;
	public string Default;
}

/// <summary>One example of a part: words, and an id the spawn button passes on when there is a build.</summary>
public sealed class CircuitHelpExampleView
{
	public string Id;
	public string Title;
	public string Text;
}

/// <summary>One row of the guide's list: a part, the door hardware, or a general guide page.</summary>
public sealed class CircuitHelpItem
{
	public string Id;
	public string Title;
	public string Category;
	public string Icon;
	public CircuitCatalogEntry Part;
}

/// <summary>Everything the guide shows about one item.</summary>
public sealed class CircuitHelpPageView
{
	public string Id;
	public string Title;
	public string Category;
	public string Icon;
	public string Summary;
	public readonly List<CircuitHelpPortView> Inputs = new();
	public readonly List<CircuitHelpPortView> Outputs = new();
	public readonly List<CircuitHelpExampleView> Examples = new();

	/// <summary>A general guide page has words only.</summary>
	public bool Topic;

	public CircuitHelpPortView Port( string id, bool input ) =>
		(input ? Inputs : Outputs).FirstOrDefault( x => string.Equals( x.Id, id, StringComparison.OrdinalIgnoreCase ) );
}

/// <summary>
/// What the Help UI reads. Names, categories and icons come from <see cref="CircuitCatalog"/>; the words
/// come from <see cref="CircuitHelpText"/>; builds come from <see cref="CircuitExamples"/>.
/// </summary>
public static class CircuitHelpData
{
	public const string Guides = "#circuit.help.guides";
	public const string Door = "control.door";
	const string TopicPrefix = "topic:";

	/// <summary>The guide's list: general pages first, then the parts this server offers, in menu order.</summary>
	public static List<CircuitHelpItem> Items()
	{
		var list = CircuitHelpText.Topics().Select( x => new CircuitHelpItem
		{
			Id = TopicPrefix + x.Id, Title = "#" + x.Key + ".title", Category = Guides, Icon = "menu_book"
		} ).ToList();
		foreach ( var entry in CircuitCatalog.All() )
		{
			if ( CircuitCatalog.IsExcluded( entry.Id ) || CircuitVoice.Disabled( entry.Id ) ) continue;
			list.Add( new CircuitHelpItem { Id = entry.Id, Title = entry.Title, Category = entry.Category, Icon = entry.Icon, Part = entry } );
		}
		// Fitted hardware is not spawned from the catalogue, but it has ports like any part.
		if ( CircuitCatalog.Find( Door ) is null && CircuitHelpText.Find( Door ) is not null )
			list.Add( new CircuitHelpItem { Id = Door, Title = "#circuit.component.door", Category = "#circuit.category.input", Icon = "door_front" } );
		return list;
	}

	public static bool Exists( string id ) => !string.IsNullOrEmpty( id ) && Items().Any( x => x.Id == id );

	static bool Has( string text, string term ) => text?.Contains( term, StringComparison.OrdinalIgnoreCase ) == true;

	public static bool Matches( CircuitHelpItem item, string search )
	{
		if ( string.IsNullOrWhiteSpace( search ) ) return true;
		var term = search.Trim();
		if ( item.Part?.Matches( term ) == true || Has( CircuitSheetPhrase.Resolve( item.Title ), term ) ) return true;
		if ( item.Id.StartsWith( TopicPrefix, StringComparison.Ordinal ) )
		{
			var topic = Topic( item.Id );
			return Has( topic?.Title, term ) || Has( topic?.Body, term );
		}
		var help = CircuitHelpText.Find( item.Id );
		return help is not null && (Has( help.Text, term ) || help.Ports.Any( x => Has( x.Id, term ) || Has( x.Text, term ) ));
	}

	static CircuitHelpTopic Topic( string id ) =>
		CircuitHelpText.Topics().FirstOrDefault( x => TopicPrefix + x.Id == id );

	public static CircuitHelpPageView Page( string id )
	{
		if ( id?.StartsWith( TopicPrefix, StringComparison.Ordinal ) == true && Topic( id ) is { } topic )
			return new CircuitHelpPageView
			{
				Id = id, Title = "#" + topic.Key + ".title", Category = Guides, Icon = "menu_book",
				Summary = "#" + topic.Key + ".body", Topic = true
			};

		var item = Items().FirstOrDefault( x => x.Id == id );
		var page = new CircuitHelpPageView
		{
			Id = id,
			Title = item?.Title ?? id,
			Category = item?.Category,
			Icon = item?.Icon ?? "help"
		};
		if ( CircuitHelpText.Find( id ) is { } help )
		{
			page.Summary = "#" + help.Key;
			foreach ( var port in help.Ports )
				(port.Input ? page.Inputs : page.Outputs).Add( new CircuitHelpPortView
				{
					Id = port.Id,
					Kind = port.Any ? "#circuit.help.any_type" : port.Type.ToString(),
					Text = "#" + port.Key,
					Range = port.Range,
					Default = port.Default
				} );
			if ( !string.IsNullOrEmpty( help.ExampleText ) )
				page.Examples.Add( new CircuitHelpExampleView
				{
					Title = "#circuit.help.wiring_example",
					Text = "#" + help.ExampleKey
				} );
		}
		// Every build that uses this part.
		foreach ( var build in CircuitExamples.All().Where( x => x.Parts.Contains( id ) ) )
			page.Examples.Add( new CircuitHelpExampleView { Id = build.Id, Title = "#" + build.Title, Text = "#" + build.Note } );
		return page;
	}

	/// <summary>A page for a part in the world: the content's words over the ports it really has now.</summary>
	public static CircuitHelpPageView Live( CircuitComponent part )
	{
		var id = part.CatalogId ?? "";
		// A part nobody wrote help for, or that another addon never listed, still gets its name and ports.
		var page = Exists( id ) || CircuitHelpText.Find( id ) is not null
			? Page( id )
			: new CircuitHelpPageView { Id = id, Title = part.GameObject.Name, Icon = "help" };
		Merge( page.Inputs, part.Ports.Inputs );
		Merge( page.Outputs, part.Ports.Outputs );
		return page;
	}

	static void Merge( List<CircuitHelpPortView> into, IReadOnlyList<CircuitPort> ports )
	{
		var written = into.ToList();
		into.Clear();
		foreach ( var port in ports )
		{
			var text = written.FirstOrDefault( x => string.Equals( x.Id, port.Id, StringComparison.OrdinalIgnoreCase ) );
			into.Add( new CircuitHelpPortView
			{
				Id = port.Id,
				Kind = port.Auto ? "#circuit.help.any_type" : port.Type.ToString(),
				Text = text?.Text,
				Range = text?.Range,
				Default = text?.Default
			} );
		}
	}
}
