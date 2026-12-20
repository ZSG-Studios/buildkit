//
// Sandbox's undo sends its owner the whole undo history each time an object joins an entry, and a
// tool can only add one object at a time. So a big stack puts one small hidden object in the history
// instead, and its copies join this bundle as they are placed: one history update per stack, not one
// per copy. Bundles hang under one hidden root per scene whose single listener (StackUndoListener)
// looks each undone object up, so an undo costs the same however many bundles the server holds.
// Undoing the bundle hands its copies to the host (StackHost.Hooks().Removed), which removes a few at
// once and the rest over the next steps. A bundle whose copies are all gone removes itself (checked a
// budget of copies per tick by the host's queue tick), so Sandbox drops the entry from the history as
// it does for any entry with nothing left.
//

/// <summary>
/// The undo entry of one big stack: a hidden, never networked or saved object holding the copies.
/// </summary>
public sealed class StackUndoBundle : Component
{
	/// <summary>
	/// How many bundled copies the host checks per tick, for all bundles together.
	/// </summary>
	public const int SweepPerTick = 64;

	/// <summary>
	/// The name of a bundle's object.
	/// </summary>
	public const string ObjectName = "stack undo";

	static readonly StackUndoSweep sweep = new();

	readonly List<GameObject> members = new();
	GameObject holder;
	int cursor;

	/// <summary>
	/// The copies one undo of this bundle removes, as far as they are still there, in the order they
	/// were placed.
	/// </summary>
	public IReadOnlyList<GameObject> Members => members;

	/// <summary>
	/// The object this bundle sits on: the one in the undo history.
	/// </summary>
	public GameObject Holder => holder;

	/// <summary>
	/// Remember the original root even after the engine detaches this bundle.
	/// </summary>
	public GameObject UndoRoot { get; private set; }

	/// <summary>
	/// Release only the closing root and its batches.
	/// </summary>
	public static void ReleaseRoot( GameObject closing ) => sweep.ReleaseRoot( closing );

	/// <summary>
	/// The connection id of the player whose stack this is (set by the tool on the host). The removal
	/// queue takes turns by it.
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// A new, empty bundle in <paramref name="scene"/>, never networked or saved, under the scene's hidden
	/// undo root, watched by the sweep.
	/// </summary>
	public static StackUndoBundle Create( Scene scene )
	{
		var parent = sweep.Root( scene );
		var go = new GameObject( parent, true, ObjectName );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "stack_undo" );

		var bundle = go.AddComponent<StackUndoBundle>();
		bundle.holder = go;
		bundle.UndoRoot = parent;
		sweep.Add( bundle );
		return bundle;
	}

	/// <summary>
	/// The live bundle whose object is <paramref name="go"/>, or null: one lookup, whatever the number of bundles.
	/// </summary>
	public static StackUndoBundle Find( GameObject go ) => sweep.Find( go );

	/// <summary>
	/// An undo has run: every bundle it removed removes its copies (<see cref="Remove"/>). One lookup per
	/// object the undo removed. Returns how many bundles it found.
	/// </summary>
	public static int Undone( UndoEvent e )
	{
		if ( e?.Objects is null ) return 0;

		var found = 0;
		foreach ( var go in e.Objects )
		{
			var bundle = sweep.Find( go );
			if ( bundle is null ) continue;

			bundle.Remove();
			found++;
		}

		return found;
	}

	/// <summary>
	/// The hidden object every bundle in <paramref name="scene"/> hangs under, with the one undo listener.
	/// </summary>
	public static GameObject Root( Scene scene ) => sweep.Root( scene );

	/// <summary>
	/// Checks up to <paramref name="budget"/> bundled copies, of every bundle in turn, forgetting the
	/// ones that are gone and removing bundles with none left. Returns how many were checked.
	/// </summary>
	public static int Sweep( int budget ) => sweep.Run( budget );

	/// <summary>
	/// How many bundles are being watched.
	/// </summary>
	public static int Watched() => sweep.Count;

	/// <summary>
	/// How many bundles an undo can find by their object.
	/// </summary>
	public static int Indexed() => sweep.Indexed;

	/// <summary>
	/// How many objects undos have looked up (lifetime), for tests and diagnostics.
	/// </summary>
	public static long Lookups() => sweep.Lookups;

	/// <summary>
	/// Whether the bundle is still there to take copies (not undone or removed).
	/// </summary>
	public bool IsOpen() => this.IsValid() && !GameObject.IsDestroyed;

	/// <summary>
	/// Adds a placed copy, which one undo of this bundle will remove.
	/// </summary>
	public void Add( GameObject copy )
	{
		if ( copy.IsValid() ) members.Add( copy );
	}

	/// <summary>
	/// Checks up to <paramref name="budget"/> of this bundle's copies, from where the last check stopped,
	/// and removes the bundle once none is left. Copies keep their order. An empty bundle is kept while
	/// <paramref name="keepEmpty"/> (its stack is still running). Returns how many it checked (at least 1).
	/// </summary>
	public int Check( int budget, bool keepEmpty = false )
	{
		var count = Math.Min( Math.Max( 1, budget ), members.Count );
		for ( var i = 0; i < count && members.Count > 0; i++ )
		{
			if ( cursor >= members.Count ) cursor = 0;

			var member = members[cursor];
			if ( member.IsValid() && !member.IsDestroyed )
			{
				cursor++;
				continue;
			}

			members.RemoveAt( cursor );
		}

		if ( members.Count == 0 && !keepEmpty && !GameObject.IsDestroyed ) GameObject.Destroy();
		return Math.Max( 1, count );
	}

	/// <summary>
	/// Whether the stack filling this bundle is still running: an empty bundle is kept until it ends.
	/// </summary>
	public bool Filling { get; set; }

	/// <summary>
	/// An undo removed this bundle: the host removes its copies (<see cref="StackHostHooks.Removed"/>), or,
	/// without the host, <see cref="RemoveMembers"/>.
	/// </summary>
	public void Remove()
	{
		var removed = StackHost.Hooks().Removed;
		if ( removed is null || !removed( this ) ) RemoveMembers();
	}

	/// <summary>
	/// Removes every bundled copy still there at once.
	/// </summary>
	public void RemoveMembers()
	{
		foreach ( var member in members )
		{
			if ( member.IsValid() && !member.IsDestroyed ) member.Destroy();
		}

		members.Clear();
	}

	/// <summary>
	/// Forgets the copies without removing them (the host's removal queue took them).
	/// </summary>
	public void ClearMembers()
	{
		members.Clear();
		cursor = 0;
	}

	protected override void OnDestroy()
	{
		sweep.Forget( this );
		base.OnDestroy();
	}
}
