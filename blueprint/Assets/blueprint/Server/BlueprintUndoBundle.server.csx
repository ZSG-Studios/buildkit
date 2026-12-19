//
// Host only. Sandbox's undo sends its owner the whole undo history each time an object joins an entry,
// and a tool can only add one object at a time. So a paste of many roots puts one small hidden object
// in the history instead: undoing it removes every root of the paste. One entry, one history update.
// Bundles hang under one hidden root per scene whose single listener (BlueprintUndoListener) looks each
// undone object up, so an undo costs the same however many bundles the server holds.
// Bundles whose roots are all gone remove themselves (checked a budget of roots per tick), so Sandbox
// drops their entry from the history as it does for any entry with nothing left. Undoing a bundle of more
// than ImmediateRoots roots hands them to BlueprintRemoval (hidden at once, removed over the next steps)
// instead of destroying them all in the undo's frame; the history entry goes at once as usual.
//

/// <summary>
/// The undo entry of one multi-root paste.
/// </summary>
public sealed class BlueprintUndoBundle : Component
{
	/// <summary>
	/// How many bundled roots are checked per tick, for all bundles together.
	/// </summary>
	public const int SweepPerTick = 64;

	static readonly BlueprintUndoSweep sweep = new();

	readonly List<GameObject> members = new();
	GameObject holder;
	int cursor;

	/// <summary>
	/// The roots one undo of this bundle removes, as far as they are still there.
	/// </summary>
	public IReadOnlyList<GameObject> Members => members;

	/// <summary>
	/// The player whose paste this is: the removal queue serves its roots in that owner's turns.
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// True once an undo removed this bundle's roots. A paste still coming in then cancels.
	/// </summary>
	public bool IsRemoved { get; private set; }

	/// <summary>
	/// The object this bundle sits on: the one in the undo history.
	/// </summary>
	public GameObject Holder => holder;

	/// <summary>
	/// A new bundle in <paramref name="scene"/>, never networked or saved, holding <paramref name="roots"/>,
	/// under the scene's hidden undo root.
	/// </summary>
	public static BlueprintUndoBundle Create( Scene scene, IEnumerable<GameObject> roots ) => Create( scene, roots, Guid.Empty );

	/// <summary>
	/// A new bundle of <paramref name="owner"/>'s paste: see <see cref="Create( Scene, IEnumerable{GameObject} )"/>.
	/// </summary>
	public static BlueprintUndoBundle Create( Scene scene, IEnumerable<GameObject> roots, Guid owner )
	{
		var go = new GameObject( sweep.Root( scene ), true, "blueprint undo" );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "blueprint_undo" );

		var bundle = go.AddComponent<BlueprintUndoBundle>();
		bundle.holder = go;
		bundle.OwnerId = owner;
		foreach ( var root in roots )
		{
			if ( root.IsValid() ) bundle.members.Add( root );
		}

		sweep.Add( bundle );
		return bundle;
	}

	/// <summary>
	/// The live bundle whose object is <paramref name="go"/>, or null: one lookup, whatever the number of bundles.
	/// </summary>
	public static BlueprintUndoBundle Find( GameObject go ) => sweep.Find( go );

	/// <summary>
	/// An undo has run: every bundle it removed removes its roots. Returns how many bundles it found.
	/// </summary>
	public static int Undone( UndoEvent e )
	{
		if ( e?.Objects is null ) return 0;

		var found = 0;
		foreach ( var go in e.Objects )
		{
			var bundle = sweep.Find( go );
			if ( bundle is null ) continue;

			bundle.RemoveMembers();
			found++;
		}

		return found;
	}

	/// <summary>
	/// The hidden object every bundle in <paramref name="scene"/> hangs under, with the one undo listener.
	/// </summary>
	public static GameObject Root( Scene scene ) => sweep.Root( scene );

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
	/// How many bundles an undo can find by their object.
	/// </summary>
	public static int Indexed() => sweep.Indexed;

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
	/// Removes every bundled root still there: at once when that is <see cref="BlueprintPolicy.ImmediateRoots"/>
	/// or fewer, otherwise through the removal queue (<see cref="BlueprintPasteDriver.RemoveRoots"/>).
	/// </summary>
	public void RemoveMembers()
	{
		IsRemoved = true;
		var scene = holder.IsValid() ? holder.Scene : Game.ActiveScene;
		BlueprintPasteDriver.RemoveRoots( scene, members, OwnerId, false );
		members.Clear();
	}

	protected override void OnDestroy()
	{
		sweep.Forget( this );
		base.OnDestroy();
	}
}
