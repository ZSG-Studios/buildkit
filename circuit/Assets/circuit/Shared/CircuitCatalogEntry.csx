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
	readonly string modelPath;
	readonly System.Func<object> settings;
	readonly string keywords;

	/// <summary>
	/// Makes an entry. Entries are listed in <see cref="CircuitCatalog"/>.
	/// </summary>
	public CircuitCatalogEntry( string id, string title, string category, string icon, System.Func<GameObject, CircuitComponent> create,
		string modelPath = null, System.Func<object> settings = null, string keywords = "" )
	{
		this.id = id;
		this.title = title;
		this.category = category;
		this.icon = icon;
		this.create = create;
		this.modelPath = modelPath;
		this.settings = settings;
		this.keywords = keywords;
	}

	/// <summary>
	/// The stable id ("gate.add"). Saved on spawned components and in tool settings, so it never changes.
	/// </summary>
	public string Id => id;

	/// <summary>
	/// The built-in name phrase ("#circuit.gate.add") or extension's English title.
	/// </summary>
	public string Title => title;

	/// <summary>
	/// The built-in category phrase or extension's English category.
	/// </summary>
	public string Category => category;

	/// <summary>
	/// The material icon name.
	/// </summary>
	public string Icon => icon;

	/// <summary>
	/// Adds the component to an object and returns it.
	/// </summary>
	public CircuitComponent Create( GameObject go )
	{
		if ( CircuitCatalog.IsExcluded( id ) ) return null;
		if ( Part is not null ) return Part.Create( go );
		return create is null ? CircuitCatalog.Make( id, go ) : create( go );
	}

	/// <summary>Extension components supply one authored housing. Built-ins use CircuitLooks.</summary>
	public bool IsExtension => modelPath is not null;
	public string ModelPath => modelPath;

	/// <summary>Optional client draft factory. Shared code never constructs or references a panel.</summary>
	public System.Func<object> Settings => Part is null ? settings : Part.HasSettings() ? Drafts( Part ) : null;

	/// <summary>The object an extension registered with, or null. A script reload keeps it.</summary>
	public CircuitExtensionPart Part { get; set; }

	static System.Func<object> Drafts( CircuitExtensionPart part ) => () => part.Settings();
	public string Keywords => keywords;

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
		// An older snapshot must still match its own metadata after a replacement.
		if ( IsExtension )
			return title.Contains( text, StringComparison.OrdinalIgnoreCase )
				|| category.Contains( text, StringComparison.OrdinalIgnoreCase )
				|| keywords.Contains( text, StringComparison.OrdinalIgnoreCase )
				|| KeyName( id ).Contains( keyed, StringComparison.OrdinalIgnoreCase );

		return CircuitCatalog.Words( id ).Contains( text, StringComparison.OrdinalIgnoreCase )
			|| (id == "display.sound_emitter" && !CircuitCatalog.IsExcluded( "output.voice_speaker" )
				&& !CircuitVoice.Disabled( "output.voice_speaker" ) && CircuitCatalog.Words( "output.voice_speaker" ).Contains( text, StringComparison.OrdinalIgnoreCase ))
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
