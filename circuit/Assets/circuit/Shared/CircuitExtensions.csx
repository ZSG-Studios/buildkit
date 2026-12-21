/// <summary>Local, script-defined Circuit components. Register the same definitions on each peer.</summary>
public sealed class CircuitExtensions
{
	public const int Version = 1;
	static readonly CircuitExtensions registry = new();
	readonly Dictionary<string, CircuitCatalogEntry> byId = new();
	readonly Dictionary<string, System.Func<CircuitComponent, bool>> restoreChecks = new();
	readonly List<CircuitCatalogEntry> ordered = new();
	IReadOnlyList<CircuitCatalogEntry> snapshot;
	int revision;
	int itemRevision;

	/// <summary>Changes when the available catalog changes.</summary>
	public static int Revision() => registry.revision + CircuitGameItems.Revision();

	/// <summary>Register a component without invoking its factory or loading any assets.</summary>
	public static bool Register( int version, string id, string title, string category, string icon,
		string modelPath, System.Func<GameObject, CircuitComponent> create,
		System.Func<object> settings = null, string keywords = "",
		System.Func<CircuitComponent, bool> matchesRestored = null )
	{
		if ( version != Version || !ValidId( id ) || create is null || !ValidModel( modelPath ) ||
			!Label( title, 64 ) || !Label( category, 48 ) || !Token( icon ) ||
			(!string.IsNullOrEmpty( keywords ) && !Label( keywords, 160 )) ||
			CircuitCatalog.IsExcluded( id ) || CircuitCatalog.Find( id ) is not null ) return false;

		var entry = new CircuitCatalogEntry( id, title, category, icon, create, modelPath, settings, keywords ?? "" );
		registry.byId.Add( id, entry );
		if ( matchesRestored is not null ) registry.restoreChecks.Add( id, matchesRestored );
		registry.ordered.Add( entry );
		registry.Changed();
		return true;
	}

	/// <summary>Only the exact current extension entry can be retired. Existing objects stay intact.</summary>
	public static bool Unregister( CircuitCatalogEntry entry )
	{
		if ( entry is null || !entry.IsExtension || Find( entry.Id ) != entry ) return false;
		registry.byId.Remove( entry.Id );
		registry.restoreChecks.Remove( entry.Id );
		registry.ordered.Remove( entry );
		registry.Changed();
		return true;
	}

	void Changed()
	{
		snapshot = null;
		revision++;
	}

	/// <summary>Only extension IDs. CircuitCatalog.Find covers built-ins as well.</summary>
	public static CircuitCatalogEntry Find( string id ) =>
		id is not null && registry.byId.TryGetValue( id, out var entry ) ? entry : null;

	// Only called during first host activation. A consumer may retire its own
	// registration in the callback, so the exact same entry must still be installed.
	internal static bool MatchesRestored( CircuitCatalogEntry entry, CircuitComponent part )
	{
		if ( entry is null || Find( entry.Id ) != entry ||
			!registry.restoreChecks.TryGetValue( entry.Id, out var matches ) ) return false;
		try
		{
			return matches( part ) && part.IsValid() && !part.GameObject.IsDestroyed &&
				part.CatalogId == entry.Id && Find( entry.Id ) == entry;
		}
		catch { return false; }
	}

	/// <summary>Stable menu order, with built-ins first. Never mutate a previously returned list.</summary>
	public static IReadOnlyList<CircuitCatalogEntry> Snapshot()
	{
		var revision = CircuitGameItems.Revision();
		if ( registry.snapshot is null || registry.itemRevision != revision )
		{
			var entries = new List<CircuitCatalogEntry>();
			foreach ( var entry in CircuitCatalog.Builtins() )
				if ( !CircuitCatalog.IsExcluded( entry.Id ) ) entries.Add( entry );
			foreach ( var entry in registry.ordered )
				if ( !CircuitCatalog.IsExcluded( entry.Id ) ) entries.Add( entry );
			registry.itemRevision = revision;
			registry.snapshot = entries.AsReadOnly();
		}
		return registry.snapshot;
	}

	static bool ValidId( string id )
	{
		if ( string.IsNullOrEmpty( id ) || id.Length > 64 ) return false;
		var parts = id.Split( '.' );
		if ( parts.Length < 2 ) return false;
		foreach ( var part in parts )
			if ( !Token( part ) || part[0] < 'a' || part[0] > 'z' ) return false;

		switch ( parts[0] )
		{
			case "circuit": case "gate": case "input": case "display": case "sensor":
			case "physics": case "comms": case "control": case "chip": return false;
		}
		return true;
	}

	static bool Token( string value )
	{
		if ( string.IsNullOrEmpty( value ) || value.Length > 64 ) return false;
		for ( var i = 0; i < value.Length; i++ )
		{
			var c = value[i];
			if ( c != '_' && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') ) return false;
		}
		return true;
	}

	static bool Label( string value, int limit )
	{
		if ( string.IsNullOrWhiteSpace( value ) || value.Length > limit || value.Trim() != value || value[0] == '#' ) return false;
		for ( var i = 0; i < value.Length; i++ )
			if ( value[i] < ' ' || value[i] > '~' || value[i] == '<' || value[i] == '>' ) return false;
		return true;
	}

	static bool ValidModel( string path )
	{
		if ( string.IsNullOrEmpty( path ) || path.Length > 240 || !path.EndsWith( ".vmdl", StringComparison.Ordinal ) ) return false;
		var name = path.Substring( 0, path.Length - 5 );
		if ( !name.Contains( "/" ) ) return false;
		foreach ( var part in name.Split( '/' ) )
			if ( !Token( part.Replace( '-', '_' ) ) ) return false;
		return true;
	}
}
