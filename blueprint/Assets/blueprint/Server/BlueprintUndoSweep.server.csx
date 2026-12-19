//
// Host only. The undo bundles still watched, swept a budget of roots per tick.
//

/// <summary>
/// Host only. The bundles still watched and where the sweep stopped.
/// </summary>
public sealed class BlueprintUndoSweep
{
	readonly List<BlueprintUndoBundle> bundles = new();
	int cursor;

	/// <summary>
	/// How many bundles are watched.
	/// </summary>
	public int Count => bundles.Count;

	/// <summary>
	/// Starts watching <paramref name="bundle"/>.
	/// </summary>
	public void Add( BlueprintUndoBundle bundle ) => bundles.Add( bundle );

	/// <summary>
	/// Checks up to <paramref name="budget"/> roots, a bundle at a time from where the last sweep
	/// stopped, visiting each bundle at most once. Returns how many it checked.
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

			done += bundle.Check( budget - done );
			cursor++;
		}

		return done;
	}
}
