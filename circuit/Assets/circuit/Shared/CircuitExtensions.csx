/// <summary>
/// One extension part. Derive from this and pass it to <see cref="CircuitExtensions.RegisterPart"/>: the
/// object and its methods survive a script reload, where a stored callback would not.
/// <para><see cref="Body"/> only builds the object, disabled: the placement preview calls it too and draws
/// every model in it. <see cref="Create"/> runs when the part is really placed. To refuse a placement
/// there, having told the player why, add <see cref="CircuitExtensions.RefusedTag"/> to the root and
/// return null: Circuit then shows no message of its own.</para>
/// </summary>
public class CircuitExtensionPart
{
	/// <summary>Add a new component to the given root and return it.</summary>
	public virtual CircuitComponent Create( GameObject root ) => null;

	/// <summary>True when <see cref="Settings"/> returns a draft.</summary>
	public virtual bool HasSettings() => false;
	public virtual object Settings() => null;

	/// <summary>True when the part is placed as its own object, made by <see cref="Body"/>.</summary>
	public virtual bool HasBody() => false;
	public virtual GameObject Body() => null;

	/// <summary>Whether a restored component is this part.</summary>
	public virtual bool MatchesRestored( CircuitComponent part ) => false;
}

/// <summary>Local, script-defined Circuit components. Register the same definitions on each peer.</summary>
public sealed class CircuitExtensions
{
	public const int Version = 1;
	public const string RefusedTag = "circuit_refused";
	static readonly CircuitExtensions registry = new();
	readonly Dictionary<string, CircuitCatalogEntry> byId = new();
	readonly Dictionary<string, System.Func<CircuitComponent, bool>> restoreChecks = new();
	readonly List<CircuitCatalogEntry> ordered = new();
	readonly Dictionary<string, System.Func<GameObject>> bodies = new();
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
		if ( create is null || !Accepts( version, id, title, category, icon, modelPath, keywords ) ) return false;

		var entry = new CircuitCatalogEntry( id, title, category, icon, create, modelPath, settings, keywords ?? "" );
		if ( matchesRestored is not null ) registry.restoreChecks.Add( id, matchesRestored );
		registry.Add( entry );
		return true;
	}

	/// <summary>
	/// The recommended registration: the part is an object, so it keeps working after a script reload.
	/// Same rules and results as <see cref="Register"/>.
	/// </summary>
	public static bool RegisterPart( int version, string id, string title, string category, string icon,
		string modelPath, CircuitExtensionPart part, string keywords = "" )
	{
		if ( part is null || !Accepts( version, id, title, category, icon, modelPath, keywords ) ) return false;

		var entry = new CircuitCatalogEntry( id, title, category, icon, null, modelPath, null, keywords ?? "" );
		entry.Part = part;
		registry.Add( entry );
		return true;
	}

	static bool Accepts( int version, string id, string title, string category, string icon, string modelPath,
		string keywords ) =>
		version == Version && ValidId( id ) && ValidModel( modelPath ) &&
		Label( title, 64 ) && Label( category, 48 ) && Token( icon ) &&
		(string.IsNullOrEmpty( keywords ) || Label( keywords, 160 )) &&
		!CircuitCatalog.IsExcluded( id ) && CircuitCatalog.Find( id ) is null;

	void Add( CircuitCatalogEntry entry )
	{
		byId.Add( entry.Id, entry );
		ordered.Add( entry );
		Changed();
	}

	/// <summary>Only the exact current extension entry can be retired. Existing objects stay intact.</summary>
	public static bool Unregister( CircuitCatalogEntry entry )
	{
		if ( entry is null || !entry.IsExtension || Find( entry.Id ) != entry ) return false;
		registry.byId.Remove( entry.Id );
		registry.restoreChecks.Remove( entry.Id );
		registry.bodies.Remove( entry.Id );
		registry.ordered.Remove( entry );
		registry.Changed();
		return true;
	}

	/// <summary>
	/// Place an extension as its own object, such as a prefab with moving parts, instead of the
	/// one-model body. The callback returns a new, disabled root that the entry's factory accepts.
	/// </summary>
	public static bool Body( CircuitCatalogEntry entry, System.Func<GameObject> create )
	{
		if ( entry is null || create is null || Find( entry.Id ) != entry ) return false;
		registry.bodies[entry.Id] = create;
		return true;
	}

	public static System.Func<GameObject> BodyOf( string id )
	{
		if ( id is null ) return null;
		if ( registry.bodies.TryGetValue( id, out var create ) ) return create;
		var part = Find( id )?.Part;
		return part is not null && part.HasBody() ? Bodies( part ) : null;
	}

	static System.Func<GameObject> Bodies( CircuitExtensionPart part ) => () => part.Body();

	/// <summary>A body stands on the surface: up is the surface normal.</summary>
	public static Transform BodyPose( Transform surface ) =>
		new( surface.Position, Rotation.LookAt( surface.Rotation.Up, surface.Rotation.Forward ) );

	/// <summary>
	/// Whether one live setting of a placed extension is a plain value. The component's
	/// ClientEditable properties still decide what is applied.
	/// </summary>
	public static bool AcceptsLive( CircuitComponent part, System.Text.Json.Nodes.JsonNode value )
	{
		var entry = part.IsValid() ? Find( part.CatalogId ) : null;
		if ( entry is null || value is null || !part.MatchesExtension( entry ) ) return false;
		switch ( value.GetValueKind() )
		{
			case System.Text.Json.JsonValueKind.True:
			case System.Text.Json.JsonValueKind.False: return true;
			case System.Text.Json.JsonValueKind.Number: return float.IsFinite( Json.FromNode<float>( value ) );
			case System.Text.Json.JsonValueKind.String: return Json.FromNode<string>( value ).Length <= 256;
			default: return false;
		}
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
		if ( entry is null || Find( entry.Id ) != entry ) return false;
		var owner = entry.Part;
		System.Func<CircuitComponent, bool> matches = null;
		if ( owner is null && !registry.restoreChecks.TryGetValue( entry.Id, out matches ) ) return false;
		try
		{
			return (owner is null ? matches( part ) : owner.MatchesRestored( part )) && part.IsValid() && !part.GameObject.IsDestroyed &&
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
