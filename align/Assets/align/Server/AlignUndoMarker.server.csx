/// <summary>
/// Host only. Sandbox's undo removes objects, so an Align move is undone through a small hidden
/// object holding this component: when the undo removes it, every object it recorded goes back to
/// where it was. One marker per action, so each action is one undo entry. Markers are listed in
/// <see cref="AlignServerHost.Undo"/>, whose single <see cref="AlignUndoListener"/> hears the undos.
/// </summary>
public sealed class AlignUndoMarker : Component
{
	readonly List<GameObject> targets = new();
	readonly List<Transform> before = new();

	/// <summary>
	/// The connection id of the player whose action this is. Set by <see cref="AlignUndoIndex.Add"/>.
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// When the marker was made. Informational: markers are trimmed in the order they were made.
	/// </summary>
	public RealTimeSince Age { get; set; }

	/// <summary>
	/// Whether <see cref="AlignUndoIndex"/> lists this marker (set by the index only).
	/// </summary>
	public bool Listed { get; set; }

	/// <summary>
	/// The object it was listed under (<see cref="AlignUndoIndex"/> only).
	/// </summary>
	public GameObject Holder { get; set; }

	/// <summary>
	/// Whether this marker has put its objects back already.
	/// </summary>
	public bool Restored { get; private set; }

	/// <summary>
	/// How many objects this marker will put back.
	/// </summary>
	public int Count => targets.Count;

	/// <summary>
	/// Remembers where <paramref name="target"/> is now, to put it back on undo.
	/// </summary>
	public void Record( GameObject target, Transform worldTransform )
	{
		if ( !target.IsValid() ) return;

		targets.Add( target );
		before.Add( worldTransform );
	}

	/// <summary>
	/// Puts every recorded object that still exists back where it was. Runs once.
	/// </summary>
	public void Restore()
	{
		if ( Restored ) return;
		Restored = true;

		for ( int i = targets.Count - 1; i >= 0; i-- )
		{
			AlignMover.Place( targets[i], before[i] );
		}
	}

	/// <summary>
	/// An undo has run: if it removed this marker, put the objects back. Returns whether it did.
	/// (The host's listener goes through <see cref="AlignUndoIndex.Undone"/>, which finds the marker
	/// by its object instead.)
	/// </summary>
	public bool Undone( UndoEvent e )
	{
		if ( e?.Objects is null || !e.Objects.Contains( GameObject ) ) return false;

		Restore();
		return true;
	}

	protected override void OnDestroy()
	{
		AlignServerHost.Undo().Forget( this );
		base.OnDestroy();
	}
}
