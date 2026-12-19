//
// Generated from shared/server/Removal.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in stack/Assets/stack/Server and is never sent to clients.
//

/// <summary>
/// Stack's one host removal queue (see <see cref="StackRemovalQueue"/>). A bundle of more
/// than the Policy's ImmediateRoots roots is handed over with <see cref="Take"/> instead of being
/// destroyed in one call; the addon's fixed update runs <see cref="Step"/> in its Removal lane,
/// skipped on catch-up steps.
/// <example><code>
/// var taken = StackRemoval.Take( members, ownerId, state.RemovalBudget, policy.RemoveObjectsPerTick );
/// if ( taken &gt;= 32 ) // send the 'stack.notice.removing' notice with the count
/// </code></example>
/// </summary>
public static class StackRemoval
{
	static readonly StackRemovalQueue queue = new();

	/// <summary>
	/// The queue.
	/// </summary>
	public static StackRemovalQueue Queue() => queue;

	/// <summary>
	/// <see cref="StackRemovalQueue.Take"/> on the addon's queue.
	/// </summary>
	public static int Take( IEnumerable<GameObject> roots, Guid owner, StackTickBudget budget, int maxObjects ) => queue.Take( roots, owner, budget, maxObjects );

	/// <summary>
	/// <see cref="StackRemovalQueue.Step"/> on the addon's queue.
	/// </summary>
	public static int Step( StackTickBudget budget, int maxObjects ) => queue.Step( budget, maxObjects );

	/// <summary>
	/// Whether <paramref name="go"/> or its root waits in the addon's queue.
	/// </summary>
	public static bool IsPending( GameObject go ) => queue.IsPending( go );

	/// <summary>
	/// <see cref="StackRemovalQueue.Flush"/> on the addon's queue. Scene end and tests only.
	/// </summary>
	public static int Flush() => queue.Flush();

	/// <summary>
	/// <see cref="StackRemovalQueue.Forget"/> on the addon's queue.
	/// </summary>
	public static void Forget( Scene scene ) => queue.Forget( scene );

	/// <summary>
	/// <see cref="StackRemovalQueue.Clear"/> on the addon's queue. Tests only.
	/// </summary>
	public static void Clear() => queue.Clear();
}
