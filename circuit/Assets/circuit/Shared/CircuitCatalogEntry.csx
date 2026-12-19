/// <summary>
/// One thing the Circuit tools can spawn: its stable id, its name, its category and how to add it.
/// </summary>
public sealed class CircuitCatalogEntry
{
	readonly string id;
	readonly string title;
	readonly string category;
	readonly string icon;
	readonly System.Func<GameObject, CircuitComponent> create;

	/// <summary>
	/// Makes an entry. Entries are listed in <see cref="CircuitCatalog"/>.
	/// </summary>
	public CircuitCatalogEntry( string id, string title, string category, string icon, System.Func<GameObject, CircuitComponent> create )
	{
		this.id = id;
		this.title = title;
		this.category = category;
		this.icon = icon;
		this.create = create;
	}

	/// <summary>
	/// The stable id ("gate.add"). Saved on spawned components and in tool settings, so it never changes.
	/// </summary>
	public string Id => id;

	/// <summary>
	/// The name phrase ("#circuit.gate.add").
	/// </summary>
	public string Title => title;

	/// <summary>
	/// The category phrase ("#circuit.category.arithmetic").
	/// </summary>
	public string Category => category;

	/// <summary>
	/// The material icon name.
	/// </summary>
	public string Icon => icon;

	/// <summary>
	/// Adds the component to an object and returns it.
	/// </summary>
	public System.Func<GameObject, CircuitComponent> Create => create;

	/// <summary>
	/// Whether this entry is a gate (listed by the gate tool), as opposed to a component.
	/// </summary>
	public bool IsGate => Id.StartsWith( "gate.", StringComparison.Ordinal );

	/// <summary>
	/// Whether <paramref name="search"/> appears in the entry's search words (its English name and
	/// synonyms, see <see cref="CircuitCatalog.Words"/>), its category's, or the last part of its name
	/// or category phrase key (spaces match underscores). Scripts can't read translated phrases, so the
	/// words are kept in English. Empty matches all.
	/// </summary>
	public bool Matches( string search )
	{
		if ( string.IsNullOrWhiteSpace( search ) ) return true;

		var text = search.Trim();
		var keyed = text.Replace( ' ', '_' );
		return CircuitCatalog.Words( id ).Contains( text, StringComparison.OrdinalIgnoreCase )
			|| CircuitCatalog.Words( category ).Contains( text, StringComparison.OrdinalIgnoreCase )
			|| KeyName( title ).Contains( keyed, StringComparison.OrdinalIgnoreCase )
			|| KeyName( category ).Contains( keyed, StringComparison.OrdinalIgnoreCase );
	}

	// "#circuit.gate.string_concat" → "string_concat": the part of a phrase key after its prefix.
	static string KeyName( string phrase )
	{
		if ( string.IsNullOrEmpty( phrase ) ) return "";

		var dot = phrase.LastIndexOf( '.' );
		var name = dot >= 0 ? phrase.Substring( dot + 1 ) : phrase;
		return name == "title" ? "" : name;
	}
}
