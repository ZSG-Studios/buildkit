//
// Host only. Sandbox's undo sends its owner the whole undo history each time an object joins an entry,
// and a tool can only add one object at a time. So a paste of many roots puts one small hidden object
// in the history instead: undoing it removes every root of the paste. One entry, one history update.
// Bundles whose roots are all gone remove themselves (checked a budget of roots per tick), so Sandbox
// drops their entry from the history as it does for any entry with nothing left.
//

/// <summary>
/// The undo entry of one multi-root paste.
/// </summary>
public sealed class BlueprintUndoBundle : Component, Global.IUndoEvents
{
	/// <summary>
	/// How many bundled roots are checked per tick, for all bundles together.
	/// </summary>
	public const int SweepPerTick = 64;

	static readonly BlueprintUndoSweep sweep = new();

	readonly List<GameObject> members = new();
	int cursor;

	/// <summary>
	/// The roots one undo of this bundle removes, as far as they are still there.
	/// </summary>
	public IReadOnlyList<GameObject> Members => members;

	/// <summary>
	/// A new bundle in <paramref name="scene"/>, never networked or saved, holding <paramref name="roots"/>.
	/// </summary>
	public static BlueprintUndoBundle Create( Scene scene, IEnumerable<GameObject> roots )
	{
		var go = new GameObject( scene, true, "blueprint undo" );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "blueprint_undo" );

		var bundle = go.AddComponent<BlueprintUndoBundle>();
		foreach ( var root in roots )
		{
			if ( root.IsValid() ) bundle.members.Add( root );
		}

		sweep.Add( bundle );
		return bundle;
	}

	/// <summary>
	/// Checks up to <paramref name="budget"/> bundled roots, of every bundle in turn, forgetting the
	/// ones that are gone and removing bundles with none left. Returns how many were checked.
	/// </summary>
	public static int Sweep( int budget ) => sweep.Run( budget );

	/// <summary>
	/// How many bundles are being watched.
	/// </summary>
	public static int Watched() => sweep.Count;

	/// <summary>
	/// Checks up to <paramref name="budget"/> of this bundle's roots, from where the last check stopped,
	/// and removes the bundle once none is left. Returns how many it checked (at least 1).
	/// </summary>
	public int Check( int budget )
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

		if ( members.Count == 0 && !GameObject.IsDestroyed ) GameObject.Destroy();
		return Math.Max( 1, count );
	}

	/// <summary>
	/// Removes every bundled root still there.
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
	/// An undo has run: if it removed this bundle, remove its roots. Returns whether it did.
	/// </summary>
	public bool Undone( UndoEvent e )
	{
		if ( e?.Objects is null || !e.Objects.Contains( GameObject ) ) return false;

		RemoveMembers();
		return true;
	}

	void Global.IUndoEvents.OnUndone( UndoEvent e ) => Undone( e );
}
