//
// Sandbox's undo sends its owner the whole undo history each time an object joins an entry, and a
// tool can only add one object at a time. So a big stack puts one small hidden object in the history
// instead, and its copies join this bundle as they are placed: one history update per stack, not one
// per copy. Undoing the bundle removes every copy still there. A bundle whose copies are all gone
// removes itself (checked a budget of copies per tick by the host's queue tick), so Sandbox drops the
// entry from the history as it does for any entry with nothing left.
//

/// <summary>
/// The undo entry of one big stack: a hidden, never networked or saved object holding the copies.
/// </summary>
public sealed class StackUndoBundle : Component, Global.IUndoEvents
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
	int cursor;

	/// <summary>
	/// The copies one undo of this bundle removes, as far as they are still there.
	/// </summary>
	public IReadOnlyList<GameObject> Members => members;

	/// <summary>
	/// A new, empty bundle in <paramref name="scene"/>, never networked or saved, watched by the sweep.
	/// </summary>
	public static StackUndoBundle Create( Scene scene )
	{
		var go = new GameObject( scene, true, ObjectName );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "stack_undo" );

		var bundle = go.AddComponent<StackUndoBundle>();
		sweep.Add( bundle );
		return bundle;
	}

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
	/// and removes the bundle once none is left. An empty bundle is kept while <paramref name="keepEmpty"/>
	/// (its stack is still running). Returns how many it checked (at least 1).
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

			members[cursor] = members[members.Count - 1];
			members.RemoveAt( members.Count - 1 );
		}

		if ( members.Count == 0 && !keepEmpty && !GameObject.IsDestroyed ) GameObject.Destroy();
		return Math.Max( 1, count );
	}

	/// <summary>
	/// Whether the stack filling this bundle is still running: an empty bundle is kept until it ends.
	/// </summary>
	public bool Filling { get; set; }

	/// <summary>
	/// Removes every bundled copy still there.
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
	/// An undo has run: if it removed this bundle, remove its copies. Returns whether it did.
	/// </summary>
	public bool Undone( UndoEvent e )
	{
		if ( e?.Objects is null || !e.Objects.Contains( GameObject ) ) return false;

		RemoveMembers();
		return true;
	}

	void Global.IUndoEvents.OnUndone( UndoEvent e ) => Undone( e );
}
