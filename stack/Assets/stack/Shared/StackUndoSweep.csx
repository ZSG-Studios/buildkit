/// <summary>
/// The undo bundles still watched and where the sweep stopped. Each tick the host checks a budget of
/// bundled copies, so a bundle whose copies are all gone removes itself.
/// </summary>
public sealed class StackUndoSweep
{
	readonly List<StackUndoBundle> bundles = new();
	int cursor;

	/// <summary>
	/// How many bundles are watched.
	/// </summary>
	public int Count => bundles.Count;

	/// <summary>
	/// Starts watching <paramref name="bundle"/>.
	/// </summary>
	public void Add( StackUndoBundle bundle ) => bundles.Add( bundle );

	/// <summary>
	/// Checks up to <paramref name="budget"/> copies, a bundle at a time from where the last sweep
	/// stopped, visiting each bundle at most once. Bundles that are gone are dropped. Returns how many
	/// it checked.
	/// </summary>
	public int Run( int budget )
	{
		var done = 0;
		var visits = bundles.Count;
		while ( done < budget && bundles.Count > 0 && visits-- > 0 )
		{
			if ( cursor >= bundles.Count ) cursor = 0;

			var bundle = bundles[cursor];
			if ( !bundle.IsValid() || bundle.GameObject.IsDestroyed )
			{
				bundles[cursor] = bundles[bundles.Count - 1];
				bundles.RemoveAt( bundles.Count - 1 );
				continue;
			}

			done += bundle.Check( budget - done, bundle.Filling );
			cursor++;
		}

		return done;
	}
}
