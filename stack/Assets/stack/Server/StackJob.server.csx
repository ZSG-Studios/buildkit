/// <summary>
/// One queued stack on the host: the placements worked out when it started, and the copies placed so
/// far. <see cref="Step"/> places the next few; the queue calls it every fixed update.
/// </summary>
public sealed class StackJob
{
	readonly List<Transform> placements;
	readonly List<GameObject> copies = new();
	int ticks;

	/// <summary>
	/// The player the copies belong to.
	/// </summary>
	public Connection Owner { get; set; }

	/// <summary>
	/// The prop being copied.
	/// </summary>
	public GameObject Source { get; set; }

	/// <summary>
	/// What was asked for (already clamped).
	/// </summary>
	public StackRequest Request { get; set; }

	/// <summary>
	/// The tool's callbacks.
	/// </summary>
	public StackJobEvents Events { get; set; }

	/// <summary>
	/// Whether the job is over, finished or stopped.
	/// </summary>
	public bool Done { get; set; }

	/// <summary>
	/// The copies placed so far.
	/// </summary>
	public IReadOnlyList<GameObject> Copies() => copies;

	/// <summary>
	/// How many copies are still to come.
	/// </summary>
	public int Remaining() => Done ? 0 : placements.Count - copies.Count;

	public StackJob( Connection owner, GameObject source, StackRequest request, List<Transform> placements, StackJobEvents events )
	{
		Owner = owner;
		Source = source;
		Request = request;
		Events = events ?? new StackJobEvents();
		this.placements = placements;
	}

	/// <summary>
	/// Places up to <paramref name="count"/> more copies. Stops early, and finishes the job, when the
	/// original is gone or no longer a usable prop, the owner lost access to it, a placed copy was
	/// removed (undone), or the tool says to stop. A count of 0 or less does nothing: the job waits.
	/// Returns true once the job is done.
	/// </summary>
	public bool Step( int count )
	{
		if ( Done ) return true;
		if ( count <= 0 ) return false;

		ticks++;
		if ( !CanContinue() )
		{
			Finish();
			return true;
		}

		for ( int n = 0; n < count && copies.Count < placements.Count; n++ )
			PlaceNext();

		if ( copies.Count >= placements.Count ) Finish();
		return Done;
	}

	/// <summary>
	/// Ends the job now, keeping the copies placed so far. Never throws: the job is done even when its
	/// end callbacks fail (that is logged), so stopping one job can't stop the host from stopping others.
	/// </summary>
	public void Stop()
	{
		if ( Done ) return;

		try
		{
			Finish();
		}
		catch ( Exception e )
		{
			Done = true;
			Log.Warning( $"Stack: a stack could not finish cleanly: {e.Message}" );
		}
	}

	bool CanContinue()
	{
		// The original must still be a prop with a model the owner may use: it can change between ticks.
		if ( !Source.IsValid() || StackSource.Find( Source ) != Source ) return false;
		if ( Owner is not null && !OwnableExtensions.HasAccess( Source, Owner ) ) return false;
		if ( Events.Alive is not null && !Events.Alive() ) return false;

		foreach ( var copy in copies )
			if ( !copy.IsValid() ) return false;

		return true;
	}

	void PlaceNext()
	{
		var index = copies.Count;
		var previous = index == 0 ? Source : copies[index - 1];
		var copy = StackCopier.Spawn( Source, placements[index], Request, Owner );
		copies.Add( copy );

		if ( Request.Weld == StackWeld.Chain )
			StackConstraints.Weld( copy, previous, !Request.NoCollide, Owner );
		else if ( Request.Weld == StackWeld.Original )
			StackConstraints.Weld( copy, Source, !Request.NoCollide, Owner );

		if ( Request.NoCollide )
			StackConstraints.NoCollide( copy, previous, Owner );

		Events.Spawned?.Invoke( copy, placements.Count - copies.Count );
	}

	void Finish()
	{
		Done = true;

		var placed = new List<GameObject>();
		foreach ( var copy in copies )
			if ( copy.IsValid() ) placed.Add( copy );

		// A stack that took more than one tick finishes later than the click, so say so.
		if ( ticks > 1 && placed.Count > 0 && Owner is not null )
		{
			Sandbox.UI.Notices.SendLocalizedNotice( Owner, "check_circle", StackLook.Accent, "#stack.done",
				new Dictionary<string, string> { { "count", placed.Count.ToString() } }, 3 );
		}

		Events.Finished?.Invoke( placed );
	}
}
