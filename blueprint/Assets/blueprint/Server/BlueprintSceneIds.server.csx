//
// Host only. The ids of every object and component in a scene, gathered only when a paste holds a
// reference it can't resolve within itself. Scripts can't look an id up in the scene's directory, so
// this replaces a walk over the whole scene per paste. The runner keeps one snapshot for every paste
// it reads, across ticks, for up to MaxAge seconds.
// - An id found in a snapshot is safe to trust even if it is older than this tick: that object was in
//   the scene, and clearing a reference to an object removed since changes nothing (it would resolve
//   to nothing anyway).
// - An id missing from a snapshot taken in an earlier tick may belong to an object made since, so it
//   walks the scene again, at most once per tick, and is then remembered as absent. An id absent at a
//   walk can't belong to an object made later: object ids are new random ids nobody knows before the
//   object exists. So ids that are never objects (an owner's connection id, a dangling reference) cost
//   one walk in all, not one per tick.
// - A snapshot taken in this tick is as fresh as a walk can be: an object made later in the same tick
//   is missed, but no blueprint can know its id yet.
//

/// <summary>
/// A snapshot of a scene's object and component ids, gathered on first use.
/// </summary>
public sealed class BlueprintSceneIds
{
	/// <summary>
	/// Seconds the runner keeps one snapshot before taking a new one on the next use.
	/// </summary>
	public const double MaxAge = 2.0;

	/// <summary>
	/// The most ids remembered as absent; past it they are forgotten, so a flood of made-up ids can't
	/// grow the snapshot without end (it only costs walks again).
	/// </summary>
	public const int MaxAbsent = 65536;

	readonly Scene scene;
	readonly HashSet<Guid> ids = new();
	readonly HashSet<Guid> absent = new();
	bool gathered;
	bool fresh;

	public BlueprintSceneIds( Scene scene )
	{
		this.scene = scene;
	}

	/// <summary>
	/// How many times the scene was walked: tests use it to check the walk is shared.
	/// </summary>
	public int Walks { get; private set; }

	/// <summary>
	/// When the scene was first walked (RealTime.Now), or a large negative number before the first walk.
	/// </summary>
	public double GatheredAt { get; private set; } = -1e9;

	/// <summary>
	/// A new tick has begun: an id this snapshot doesn't know, and didn't find absent before, walks the
	/// scene again, once.
	/// </summary>
	public void NewTick() => fresh = false;

	/// <summary>
	/// True when an object or component with <paramref name="id"/> lives in the scene.
	/// </summary>
	public bool Contains( string id )
	{
		if ( !Guid.TryParse( id, out var guid ) ) return false;
		if ( !gathered ) Gather();
		if ( ids.Contains( guid ) ) return true;
		if ( absent.Contains( guid ) ) return false;

		if ( !fresh )
		{
			Gather();
			if ( ids.Contains( guid ) ) return true;
		}

		if ( absent.Count >= MaxAbsent ) absent.Clear();
		absent.Add( guid );
		return false;
	}

	void Gather()
	{
		if ( !gathered ) GatheredAt = RealTime.Now;

		ids.Clear();
		gathered = true;
		fresh = true;
		Walks++;
		if ( !scene.IsValid() ) return;

		foreach ( var go in scene.GetAllObjects( false ) )
		{
			ids.Add( go.Id );
			foreach ( var component in go.Components.GetAll() ) ids.Add( component.Id );
		}
	}
}
