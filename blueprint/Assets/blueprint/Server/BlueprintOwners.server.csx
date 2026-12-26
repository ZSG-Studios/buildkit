//
// Generated from shared/server/Owners.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>
/// The test seam of <see cref="BlueprintOwners"/>: owners that count as connected without a real
/// connection, and objects keyed to them. Only tests write to it, and they empty it afterwards.
/// </summary>
public sealed class BlueprintOwnersState
{
	/// <summary>
	/// Owner ids that count as connected (scripts can't create a Connection).
	/// </summary>
	public readonly HashSet<Guid> Simulated = new();

	/// <summary>
	/// Root objects keyed to a simulated owner, read by <see cref="BlueprintOwners.KeyOf"/>.
	/// </summary>
	public readonly Dictionary<GameObject, Guid> Keys = new();
}

/// <summary>
/// Who counts as a connected owner on Blueprint's host. Production code asks here instead of
/// Connection directly, so tests can drive 64 owners from one local player. When the seam is empty
/// the extra cost is one count check.
/// </summary>
public static class BlueprintOwners
{
	static readonly BlueprintOwnersState state = new();

	/// <summary>
	/// The seam. Tests only.
	/// </summary>
	public static BlueprintOwnersState State() => state;

	/// <summary>
	/// Name a player-created root from the host's owner, never from ownership data in a save.
	/// Preserve custom labels and replace any prior SteamID64 prefixes on repeated copies.
	/// </summary>
	public static string HierarchyName( Connection owner, string name, string modelPath = null, GameObject root = null )
	{
		if ( owner is null ) return name;
		var label = (name ?? "").Trim();
		while ( label.Length >= 19 && label[0] == '[' && label[18] == ']' )
		{
			var i = 1;
			while ( i < 18 && label[i] >= '0' && label[i] <= '9' ) i++;
			if ( i != 18 ) break;
			label = label.Substring( 19 ).TrimStart();
		}

		// Only these exact fixture defaults stand in for a model. A custom label may
		// contain the same words. Look up the pasted root's own renderer only if needed.
		var placeholder = label == "blueprint_test_prop" || label == "blueprint_test_loose";
		if ( placeholder || label.Length == 0 || label == "GameObject" || label == "Prop" || label == "prop" )
		{
			if ( root.IsValid() )
			{
				modelPath = root.GetComponent<Prop>( true )?.Model?.Name;
				if ( string.IsNullOrWhiteSpace( modelPath ) )
					modelPath = root.GetComponent<ModelRenderer>( true )?.Model?.Name;
			}
			if ( !string.IsNullOrWhiteSpace( modelPath ) ) label = modelPath;
			else if ( !placeholder ) label = "Prop";
		}

		if ( label.EndsWith( ".vmdl" ) || label.EndsWith( ".vmdl_c" ) )
		{
			label = label.Replace( '\\', '/' );
			label = label.Substring( label.LastIndexOf( '/' ) + 1 );
			label = label.Substring( 0, label.LastIndexOf( '.' ) ).Replace( '_', ' ' ).Trim();
			// Only format model filenames. Keep existing acronyms and mixed-case words intact.
			var words = label.Split( ' ' );
			for ( int i = 0; i < words.Length; i++ )
			{
				var word = words[i];
				if ( word.Length > 0 && word == word.ToLowerInvariant() )
					words[i] = word.Substring( 0, 1 ).ToUpperInvariant() + word.Substring( 1 );
			}
			label = string.Join( " ", words );
		}
		if ( label.StartsWith( "circuit_gate_" ) || label.StartsWith( "circuit_input_" ) ||
			label.StartsWith( "circuit_output_" ) || label.StartsWith( "circuit_display_" ) || label.StartsWith( "circuit_physics_" ) ||
			label.StartsWith( "circuit_sensor_" ) || label.StartsWith( "circuit_comms_" ) || label == "circuit_chip" )
		{
			// Older saves used the internal category and part id.
			var split = label.IndexOf( '_', 8 );
			var gate = label.StartsWith( "circuit_gate_" );
			if ( label == "circuit_chip" ) label = "Expression Chip";
			else if ( split > 8 && split + 1 < label.Length )
			{
				label = label.Substring( split + 1 ).Replace( '_', ' ' );
				label = label.Substring( 0, 1 ).ToUpperInvariant() + label.Substring( 1 );
				if ( gate ) label += " Gate";
			}
		}
		if ( label.Length == 0 ) label = "Prop";
		var steam = owner.SteamId.ToString();
		if ( steam.Length != 17 ) return label;
		for ( var i = 0; i < steam.Length; i++ )
			if ( steam[i] < '0' || steam[i] > '9' ) return label;
		return "[" + steam + "] " + label;
	}

	/// <summary>
	/// Whether <paramref name="id"/> is a connected player (or a simulated one in a test).
	/// </summary>
	public static bool Connected( Guid id )
	{
		if ( id == Guid.Empty ) return false;
		if ( state.Simulated.Count > 0 && state.Simulated.Contains( id ) ) return true;
		return Connection.Find( id ) is not null;
	}

	/// <summary>
	/// Adds every connected player's id (and every simulated owner) to <paramref name="into"/>.
	/// </summary>
	public static void AddConnectedIds( HashSet<Guid> into )
	{
		if ( into is null ) return;
		var all = Connection.All;
		for ( var i = 0; i < all.Count; i++ )
		{
			if ( all[i] is not null ) into.Add( all[i].Id );
		}
		if ( state.Simulated.Count == 0 ) return;
		foreach ( var id in state.Simulated ) into.Add( id );
	}

	/// <summary>
	/// The owner a test keyed <paramref name="go"/>'s root to, or <paramref name="fallback"/>
	/// (always, outside tests).
	/// </summary>
	public static Guid KeyOf( GameObject go, Guid fallback )
	{
		if ( state.Keys.Count == 0 || !go.IsValid() ) return fallback;
		return state.Keys.TryGetValue( go.Root, out var key ) ? key : fallback;
	}

	/// <summary>
	/// True when no test has put anything in the seam.
	/// </summary>
	public static bool IsEmpty() => state.Simulated.Count == 0 && state.Keys.Count == 0;

	/// <summary>
	/// Empties the seam. Tests call it in a finally block.
	/// </summary>
	public static void Clear()
	{
		state.Simulated.Clear();
		state.Keys.Clear();
	}
}
