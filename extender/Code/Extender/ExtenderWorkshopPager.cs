namespace Sandbox;

/// <summary>
/// Sandbox's WorkshopPager over two queries merged into one list: Sandbox's Workshop items and this game's own,
/// which the engine tags with <see cref="Game.Ident"/> when they are published. Patch-Sandbox.ps1 puts it into the
/// copied WorkshopGrid.
/// </summary>
internal sealed class ExtenderWorkshopPager
{
	sealed class Source
	{
		internal Storage.Query Query;
		internal Storage.QueryResult Last;
		internal readonly Queue<Storage.QueryItem> Waiting = new();

		/// <summary>Whether Steam may have more than what is waiting.</summary>
		internal bool More => Last is null || Last.HasMoreResults();

		internal async Task Fill()
		{
			// A page can come back empty with more behind it.
			while ( Waiting.Count == 0 && More )
			{
				var result = await (Last is null ? Query.Run() : Last.GetNextResults());

				// A failed query ends its own list; the other one still shows.
				Last = result.Failed ? new Storage.QueryResult() : result;
				foreach ( var item in result.Items )
					Waiting.Enqueue( item );
			}
		}
	}

	readonly Func<Storage.Query> _createQuery;
	readonly Action _changed;
	readonly HashSet<ulong> _seen = new();
	readonly List<Source> _sources = new();
	int _generation;

	public List<Storage.QueryItem> Items { get; } = new();
	public bool Loading { get; private set; }
	public bool Started => _generation > 0;

	/// <param name="createQuery">Builds the query for Sandbox's items, a new one every call.</param>
	public ExtenderWorkshopPager( Func<Storage.Query> createQuery, Action changed )
	{
		_createQuery = createQuery;
		_changed = changed;
	}

	public Task Restart()
	{
		_generation++;
		Items.Clear();
		_seen.Clear();
		_sources.Clear();

		var sandbox = _createQuery();
		_sources.Add( new Source { Query = sandbox } );

		if ( Buildkit.Extender.HostOptions.OwnWorkshopItems && sandbox.KeyValues["package"] != Game.Ident )
		{
			var own = _createQuery();
			own.KeyValues["package"] = Game.Ident;
			_sources.Add( new Source { Query = own } );
		}

		return Next();
	}

	public void LoadMore()
	{
		if ( Loading || !_sources.Any( x => x.Waiting.Count > 0 || x.More ) ) return;
		_ = Next();
	}

	async Task Next()
	{
		var generation = _generation;
		var sources = _sources.ToArray();
		if ( sources.Length == 0 ) return;

		Loading = true;
		_changed?.Invoke();

		// Both are asked at once; Task.WhenAll is not allowed in game code.
		foreach ( var fill in sources.Select( x => x.Fill() ).ToArray() )
			await fill;
		if ( generation != _generation ) return;

		// Take the better of the two front items until a list runs out that Steam has more of: its next item could
		// belong before anything left in the other. Each list keeps Steam's own order within itself.
		var order = sources[0].Query.SortOrder;
		while ( !sources.Any( x => x.Waiting.Count == 0 && x.More ) )
		{
			Source best = null;
			foreach ( var source in sources )
			{
				if ( source.Waiting.Count == 0 ) continue;
				if ( best is null || Before( source.Waiting.Peek(), best.Waiting.Peek(), order ) ) best = source;
			}

			if ( best is null ) break;

			var item = best.Waiting.Dequeue();
			if ( _seen.Add( item.Id ) ) Items.Add( item );
		}

		Loading = false;
		_changed?.Invoke();
	}

	// Popular and trending have no number Steam hands out; the score is what the engine sorts account lists by.
	static bool Before( Storage.QueryItem a, Storage.QueryItem b, Storage.SortOrder order ) =>
		order == Storage.SortOrder.RankedByPublicationDate ? a.Created > b.Created : a.Score > b.Score;
}
