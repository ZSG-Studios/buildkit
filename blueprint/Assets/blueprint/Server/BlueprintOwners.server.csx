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
		foreach ( var connection in Connection.All )
		{
			if ( connection is not null ) into.Add( connection.Id );
		}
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
