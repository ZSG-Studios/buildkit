//
// Host only. One paste, in stages. PrepareStep reads objects switched off and off the network, one
// slice of roots at a time within the runner's read budget: the blueprint's roots are split into
// strongly connected components in reference order (BlueprintClusters), and consecutive components are
// packed into slices of at most ReadSliceObjects objects, so a reference to another slice always
// points at a root read in an earlier batch, where the engine resolves it (BlueprintSplitReadTests).
// A cycle too big for one slice is read root by root: properties pointing at a root not read yet are
// held back and given to their components once every root is in, while all are still switched off.
// One root of more than MaxGroupObjects objects refuses the paste with group_too_big before anything
// is read. Each slice is checked against the blocklist, has its
// constraints stripped or bodies frozen if asked, and gets its owner as it comes in. Once the last
// slice is in, the host's checks run (OnPrepared). Step then brings roots onto the network within a
// budget of objects per tick. Constraints wait until every body is in, then switch on together, and
// the roots holding them, and the roots linked or wired to another root, are re-sent to clients a few
// per tick.
// BlueprintPasteDriver decides when each stage runs, one item per turn (one walk batch, one read
// slice, one batch of roots, the constraint switch-on, or one re-send batch); Prepare, Step( n ) and
// RunToEnd run a paste by hand. Reach, scale and real numbers are measured on each slice as it is
// read, so the host's checks after the last read don't walk the whole paste again. A cancelled or
// discarded paste hands its roots to BlueprintRemoval instead of
// destroying them in one call, and a paste whose undo bundle was undone while it was still coming in
// cancels: no unreleased root is switched on.
//

using System.Text.Json.Nodes;

/// <summary>
/// A queued paste of one blueprint.
/// </summary>
public sealed class BlueprintPasteJob
{
	readonly Scene scene;
	// Identity only. A retained job must not keep its runner alive through this token.
	internal object RunnerToken { get; set; }

	internal bool CanDetach( object token ) =>
		RunnerToken == token && (IsDone || !scene.IsValid() || scene.IsDestroyed);
	readonly Connection owner;
	readonly JsonArray source;
	readonly int totalObjects;
	readonly Transform placement;
	readonly Transform? copyOrigin;
	readonly bool frozen;
	readonly bool keepConstraints;
	readonly List<GameObject> deferredObjects = new();
	readonly List<Component> deferredComponents = new();
	readonly List<int> sizes = new();
	readonly List<GameObject> refresh = new();
	readonly List<GameObject> linked = new();
	Dictionary<GameObject, GameObject> linkParents;
	int firstLinkChild;
	readonly List<int> sliceRoots = new();
	int refreshed;
	bool releasing;
	Dictionary<string, Guid> idMap;
	GameObject[] byIndex;
	int nextRoot;
	// Roots in read order, and what a slice had to leave out until the rest of its cycle is in.
	readonly List<int> order = new();
	readonly List<LaterValues> later = new();
	bool started;
	bool measuredFinite = true;
	float measuredFarthest;
	float measuredScale;

	/// <summary>
	/// Every root the paste creates, in blueprint order once it is read. While it is being read, the
	/// roots read so far, in the order they were read.
	/// </summary>
	public List<GameObject> Roots { get; private set; } = new();

	/// <summary>
	/// How many roots are in the world so far.
	/// </summary>
	public int Spawned { get; private set; }

	/// <summary>
	/// How many roots the paste creates: the blueprint's entries until it is read, then what was read.
	/// </summary>
	public int Total => IsPrepared ? Roots.Count : (source?.Count ?? 0);

	/// <summary>
	/// How many objects the blueprint holds, children included: what reading it costs.
	/// </summary>
	public int TotalObjects => totalObjects;

	/// <summary>
	/// The id of the connection the paste belongs to. The driver cancels the paste once no connection has it.
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// The player the paste belongs to.
	/// </summary>
	public Connection Owner => owner;

	/// <summary>
	/// True once every object is read and the paste may come in.
	/// </summary>
	public bool IsPrepared { get; private set; }

	/// <summary>
	/// True once every root is in and the constraints are on, while the roots holding them are re-sent.
	/// </summary>
	public bool IsReleasing => releasing && !IsDone;

	/// <summary>
	/// True once every root has been brought in (or passed over as removed), before or while releasing.
	/// </summary>
	public bool AllIn => IsPrepared && !IsDone && Spawned >= Roots.Count;

	/// <summary>
	/// True once the paste finished or was cancelled.
	/// </summary>
	public bool IsDone { get; private set; }

	/// <summary>
	/// True when the paste was cancelled, or every object it made was removed before it finished.
	/// </summary>
	public bool IsCancelled { get; private set; }

	/// <summary>
	/// The object ids the blueprint holds (see <see cref="BlueprintSanitizer.CollectIds"/>), kept with
	/// the held blueprint so each paste doesn't collect them again; null to take them from <see cref="Clusters"/>.
	/// </summary>
	public List<string> Ids { get; set; }

	/// <summary>
	/// The groups of roots read together, kept with the held blueprint so each paste doesn't find them
	/// again; null to find them on the first read.
	/// </summary>
	public BlueprintClusters Clusters { get; set; }

	/// <summary>
	/// How many objects, children included, have been read so far.
	/// </summary>
	public int ReadObjects { get; private set; }

	/// <summary>
	/// True once reading has begun (walking the blueprint for its groups, or reading them) but isn't done.
	/// </summary>
	public bool IsReading => started && !IsPrepared && !IsDone;

	/// <summary>
	/// Constraint targets, linked roots and their independently networked link children.
	/// Filled after the last root comes in.
	/// </summary>
	public IReadOnlyList<GameObject> RefreshTargets => refresh;

	/// <summary>
	/// True when the paste can no longer finish because its runner is gone: the scene closed, or the
	/// runner was removed or no longer holds it. An unfinished paste in that state is cancelled by
	/// <see cref="BlueprintCaller.IsPasting"/>, so its player isn't left waiting for it forever.
	/// </summary>
	public bool IsOrphaned
	{
		get
		{
			if ( !scene.IsValid() ) return true;

			var driver = BlueprintPasteDriver.Find( scene );
			return driver is null || !driver.Holds( this );
		}
	}

	/// <summary>
	/// What the host does once the paste is read: its checks, undo and spawn events. Returns null, or a
	/// refusal that discards the paste. Set by <see cref="BlueprintServerHost"/>.
	/// </summary>
	public System.Func<BlueprintPasteJob, string> OnPrepared { get; set; }

	/// <summary>
	/// The refusal that ended a paste read on a later tick, or null.
	/// </summary>
	public string Refusal { get; set; }

	public const string TimeoutReason = "blueprint.refuse.paste_timeout";

	// Absolute host time, including the queue. A manually constructed job has no
	// admission deadline until assigned one. The per-turn CPU budget is separate.
	public double ExpiresAtMs { get; set; } = double.PositiveInfinity;
	internal BlueprintCaller Admission { get; set; }

	int itemRevision = -1;

	internal string AdmissionRefusal()
	{
		if ( Admission is not null )
		{
			if ( scene != Game.ActiveScene || owner is null || Connection.Find( OwnerId ) != owner ||
				Admission.Job != this || BlueprintCallers.For( owner ) != Admission ) return "blueprint.refuse.dropped";
			var reason = BlueprintPolicy.Current().Allow?.Invoke( owner );
			if ( IsDone ) return Refusal ?? "blueprint.refuse.dropped";
			if ( reason is not null ) return reason;
		}
		var revision = BlueprintGameItems.Revision();
		if ( itemRevision == revision ) return null;
		if ( !BlueprintCircuitFormat.Allowed( source ) ) return "blueprint.refuse.not_allowed";
		itemRevision = revision;
		return null;
	}

	bool StopIfDenied()
	{
		var reason = AdmissionRefusal();
		if ( reason is null ) return IsDone;
		if ( !IsDone )
		{
			Refusal = reason;
			if ( Admission?.Job == this ) Admission.Job = null;
			Cancel();
			if ( owner is not null && Connection.Find( OwnerId ) == owner ) BlueprintOnce.Refuse( owner, Refusal );
		}
		return true;
	}

	public bool Expired( double nowMs ) => !IsDone && nowMs >= ExpiresAtMs;

	internal bool StopIfExpired()
	{
		if ( !IsDone && ExpiresAtMs != double.PositiveInfinity && Expired( BlueprintClock.Now() ) ) Expire();
		return IsDone;
	}

	public void Expire()
	{
		if ( IsDone ) return;

		// Latch before disabling anything. Callbacks can cancel this job or install
		// a new one. Neither should repeat rollback or clear another job.
		var session = Admission;
		Refuse( TimeoutReason );
		DropWarmup();
		OnPrepared = null;
		if ( session?.Job == this ) session.Job = null;

		// Even a single root must wait for the removal lane on overloaded ticks.
		// The regular bundle sweep retires the undo holder once its members are gone.
		BlueprintRemoval.Take( Roots, OwnerId, null, 0 );
		if ( owner is not null && owner.Id == OwnerId && Connection.Find( OwnerId ) == owner )
			BlueprintOnce.Refuse( owner, TimeoutReason );
	}

	/// <summary>
	/// Where reach is measured from while the paste is read (the pasting player's position), or null to
	/// measure nothing while reading. See <see cref="MeasuredFarthest"/>.
	/// </summary>
	public Vector3? MeasureFrom { get; set; }

	/// <summary>
	/// The largest distance from <see cref="MeasureFrom"/> to any object read so far, children included
	/// (infinity for one that isn't at a real position). Measured group by group while reading, so the
	/// host's checks don't walk the whole paste again: <see cref="FarthestFrom"/> without the walk.
	/// </summary>
	public float MeasuredFarthest => measuredFarthest;

	/// <summary>
	/// The largest world scale along any axis of any object read so far (infinity for one that isn't a
	/// real number): <see cref="LargestScale"/> without the walk.
	/// </summary>
	public float MeasuredScale => measuredScale;

	/// <summary>
	/// Whether every object read so far has a real position, rotation and scale: <see cref="IsFinite"/>
	/// without the walk.
	/// </summary>
	public bool MeasuredFinite => measuredFinite;

	/// <summary>
	/// The undo bundle of this paste, once it is read (null for a single root). When it is undone while
	/// roots are still coming in, the paste cancels.
	/// </summary>
	public BlueprintUndoBundle Bundle { get; set; }

	/// <summary>
	/// How far reading has got: roots walked for groups plus objects read. The runner compares it before
	/// and after a read turn to tell a read that waits for the budget from one that did something.
	/// </summary>
	public int ReadProgress => ReadObjects + (Clusters?.Walked ?? 0);

	/// <summary>
	/// A paste of <paramref name="blueprint"/>'s objects (copied, the blueprint is left alone) placed at
	/// <paramref name="at"/> and owned by <paramref name="pastedBy"/>.
	/// </summary>
	public BlueprintPasteJob( Scene scene, Connection pastedBy, BlueprintData blueprint, Transform at, bool frozen, bool keepConstraints )
	{
		this.scene = scene;
		owner = pastedBy;
		OwnerId = pastedBy?.Id ?? Guid.Empty;
		source = blueprint?.Objects;
		copyOrigin = blueprint?.Origin;
		totalObjects = blueprint?.TotalObjects ?? 0;
		placement = at;
		this.frozen = frozen;
		this.keepConstraints = keepConstraints;
	}

	/// <summary>
	/// Reads every object that isn't read yet, switched off, a group of roots per batch, then runs
	/// <see cref="OnPrepared"/>. Returns null, or a refusal reason code after removing whatever it read.
	/// </summary>
	public string Prepare() => PrepareStep( null );

	/// <summary>
	/// Reads one item, switched off: with <paramref name="driver"/>, the next roots walked for groups, or
	/// else the next group of roots in one batch, if the driver's read budget takes it
	/// (<see cref="BlueprintPasteDriver.TryReserve"/>); with null, everything. After the last group it runs
	/// <see cref="OnPrepared"/>. Returns null (see <see cref="IsPrepared"/> for whether it is all in, and
	/// <see cref="ReadProgress"/> for whether it read anything), or a refusal reason code after removing
	/// whatever it read.
	/// </summary>
	public string PrepareStep( BlueprintPasteDriver driver )
	{
		// A paste that throws must end here: tried again next tick, it would leave more behind each time.
		try { return PrepareTurn( driver ); }
		catch ( Exception e ) { return Fail( e ); }
	}

	/// <summary>Why a paste that threw stopped.</summary>
	public const string FailedReason = "blueprint.refuse.failed";

	/// <summary>Run after each slice is read. Tests use it to make a paste fail halfway.</summary>
	public Action<BlueprintPasteJob> SliceRead { get; set; }

	// Logs the error once, removes all this paste made and frees its place. The runner tells the player.
	string Fail( Exception e )
	{
		Log.Error( e, $"Blueprint paste stopped: {e.Message}" );
		var session = Admission;
		Admission = null;
		if ( session?.Job == this ) session.Job = null;
		OnPrepared = null;
		later.Clear();
		DropWarmup();
		BlueprintPasteDriver.RemoveRoots( scene, Roots, OwnerId, true );
		Roots.Clear();
		sizes.Clear();
		byIndex = new GameObject[0];
		return Refuse( FailedReason );
	}

	string PrepareTurn( BlueprintPasteDriver driver )
	{
		if ( StopIfExpired() ) return Refusal ?? "blueprint.refuse.empty";
		if ( IsPrepared ) return null;
		if ( source is null || source.Count == 0 ) return Refuse( "blueprint.refuse.empty" );
		if ( !scene.IsValid() )
		{
			Discard();
			return Refuse( "blueprint.refuse.unavailable" );
		}

		var denied = AdmissionRefusal();
		if ( denied is not null )
		{
			Discard();
			return Refuse( denied );
		}

		// The first paste of a held blueprint walks it for its groups first, within the same budget.
		started = true;
		if ( Clusters is null || ((Clusters.IsComplete || Clusters.Walked > 0) && !Clusters.Matches( source )) )
			Clusters = new BlueprintClusters();
		Clusters.GroupCap = BlueprintPolicy.Current().MaxGroupObjects;
		var walked = Clusters.Walked;
		var complete = Clusters.IsComplete;
		var walkedAll = Clusters.Step( source, driver );
		if ( StopIfExpired() ) return Refusal;
		if ( !walkedAll ) return null;
		if ( Clusters.UnsupportedCircuit ) return Refuse( BlueprintCircuitFormat.Refusal );

		// Under the runner, walking is an item of its own: the first group is read on the next turn.
		if ( driver is not null && !complete && Clusters.Walked > walked ) return null;

		// A group no read order can split (a cycle of roots, or one root alone) that is bigger than the
		// cap would be one unbounded read: refuse before anything is read. Held blueprints walked under
		// an older cap are refused the same way.
		var policy = BlueprintPolicy.Current();
		// A held blueprint keeps its walk, so the cap is asked again of the sizes it measured.
		if ( Clusters.TooBig || (policy.MaxGroupObjects > 0 && Clusters.Sizes.Any( x => x > policy.MaxGroupObjects )) )
		{
			Discard();
			return Refuse( "blueprint.refuse.group_too_big" );
		}

		if ( idMap is null )
		{
			if ( !Clusters.Available() ) return Refuse( "blueprint.refuse.circuit_unavailable" );
			idMap = BlueprintSanitizer.FreshIds( Ids ?? Clusters.Ids );
			byIndex = new GameObject[source.Count];
		}

		// References outside the paste are checked against the runner's shared snapshot of the scene's ids.
		var sceneIds = (driver ?? BlueprintPasteDriver.Find( scene ))?.SceneIds ?? new BlueprintSceneIds( scene );

		if ( order.Count == 0 )
		{
			foreach ( var group in Clusters.Groups ) order.AddRange( group );
		}

		var maxSlice = policy.ReadSliceObjects <= 0 ? int.MaxValue : policy.ReadSliceObjects;
		while ( nextRoot < order.Count )
		{
			// Roots in read order packed into one slice of at most ReadSliceObjects objects; one that
			// alone is bigger is a slice of its own. A reference to a root of an earlier slice resolves
			// as it is read; one forward, around a cycle, is put back once every root is in. nextRoot
			// only moves past the slice once it has been read, so a slice that waits for the next tick
			// is packed again, whole.
			sliceRoots.Clear();
			var sliceObjects = 0;
			var sliceEnd = nextRoot;
			while ( sliceEnd < order.Count )
			{
				var cost = Clusters.Sizes[order[sliceEnd]];
				if ( sliceRoots.Count > 0 && sliceObjects + cost > maxSlice ) break;

				sliceRoots.Add( order[sliceEnd] );
				sliceObjects += cost;
				sliceEnd++;
			}

			if ( StopIfExpired() ) return Refusal;
			if ( driver is not null && !driver.TryReserve( sliceObjects ) ) return null;

			var refused = ReadGroup( sliceRoots, sceneIds );
			if ( refused == TimeoutReason ) Expire();
			if ( StopIfExpired() ) return Refusal;
			if ( refused is not null )
			{
				Discard();
				return Refuse( refused );
			}

			nextRoot = sliceEnd;
			ReadObjects += sliceObjects;
			SliceRead?.Invoke( this );

			// Under the runner, one slice per turn; the last one goes on to the host's checks.
			if ( driver is not null && nextRoot < order.Count ) return null;
		}

		Reconnect();

		// Every group is in: the roots go back into blueprint order.
		Roots.Clear();
		sizes.Clear();
		for ( var i = 0; i < byIndex.Length; i++ )
		{
			var go = byIndex[i];
			if ( !go.IsValid() ) continue;

			Roots.Add( go );
			sizes.Add( Clusters.Sizes[i] );
		}

		byIndex = new GameObject[0];
		if ( Roots.Count == 0 ) return Refuse( "blueprint.refuse.empty" );

		if ( StopIfExpired() ) return Refusal;
		IsPrepared = true;
		var refusal = OnPrepared?.Invoke( this );
		if ( StopIfExpired() ) return Refusal ?? "blueprint.refuse.dropped";
		if ( refusal is not null )
		{
			Discard();
			return Refuse( refusal );
		}

		return null;
	}

	// Reads one group of roots in one batch, so references between them resolve, then checks and readies
	// them. Null, or a refusal; whatever was read is in Roots, so the caller discards it.
	string ReadGroup( List<int> group, BlueprintSceneIds sceneIds )
	{
		var read = new List<GameObject>();
		var waiting = new HashSet<int>( group );
		using ( scene.BatchGroup() )
		{
			foreach ( var index in group )
			{
				if ( source[index] is not JsonObject original ) continue;

				// Each root is copied and rewritten on its own: the held blueprint stays as it is.
				var obj = original.DeepClone().AsObject();
				if ( Clusters.HasCircuit ) BlueprintCircuitFormat.PreparePaths( obj, idMap, copyOrigin, placement );
				var forward = new List<LaterValues>();
				FindForward( obj, waiting, forward );
				BlueprintSanitizer.Rewrite( obj, idMap, sceneIds );
				foreach ( var values in forward ) values.TakeOut();

				// An object the engine wouldn't read (a NaN or infinite transform throws): not a blueprint.
				if ( ExpiresAtMs != double.PositiveInfinity && Expired( BlueprintClock.Now() ) ) return TimeoutReason;
				var go = Read( obj );
				if ( go is null ) return "blueprint.refuse.bad_file";

				Roots.Add( go );
				sizes.Add( Clusters.Sizes[index] );
				byIndex[index] = go;
				read.Add( go );
				foreach ( var values in forward )
				{
					values.Root = go;
					later.Add( values );
				}
			}
		}

		if ( StopIfExpired() ) return Refusal;
		read.RemoveAll( x => !x.IsValid() );
		if ( BlueprintBlocklist.FindBlocked( read ) is not null ) return "blueprint.refuse.blocked";

		foreach ( var root in read )
		{
			if ( MeasureFrom is { } from ) Measure( root, from );
			if ( !keepConstraints ) BlueprintConstraints.Strip( root );
			if ( frozen ) BlueprintConstraints.Freeze( root );
			BlueprintConstraints.Defer( root, deferredObjects, deferredComponents );
			SetOwner( root );
			CollectLinks( root );
		}

		return null;
	}

	// Reach, scale and real numbers of one root just read, every object under it, as FarthestFrom,
	// LargestScale and IsFinite measure them, so the host's checks after the last read cost nothing more.
	void Measure( GameObject root, Vector3 from )
	{
		foreach ( var go in root.GetAllObjects( false ) )
		{
			var world = go.WorldTransform;
			if ( !BlueprintPlacement.IsFinite( world ) ) measuredFinite = false;

			var distance = go.WorldPosition.Distance( from );
			if ( !float.IsFinite( distance ) ) measuredFarthest = float.PositiveInfinity;
			else if ( distance > measuredFarthest ) measuredFarthest = distance;

			var scale = go.WorldScale;
			if ( !BlueprintPlacement.IsFinite( scale ) ) measuredScale = float.PositiveInfinity;
			else measuredScale = Math.Max( measuredScale, Math.Max( Math.Abs( scale.x ), Math.Max( Math.Abs( scale.y ), Math.Abs( scale.z ) ) ) );
		}
	}

	// A root can have several link children. Remember them during the existing read slice.
	// Their network roots are only known after spawning.
	void CollectLinks( GameObject root )
	{
		var found = false;
		foreach ( var link in root.GetComponentsInChildren<ManualLink>( true, true ) )
		{
			if ( !link.Body.IsValid() || link.Body.Root == root ) continue;
			found = true;
			if ( link.GameObject == root ) continue;
			linkParents ??= new Dictionary<GameObject, GameObject>();
			linkParents[link.GameObject] = root;
		}

		if ( found ) linked.Add( root );
	}

	string Refuse( string reason )
	{
		linkParents = null;
		Admission = null;
		Refusal = reason;
		IsCancelled = true;
		IsDone = true;
		return reason;
	}

	GameObject Read( JsonObject obj )
	{
		var position = BlueprintShape.ReadVector( obj["Position"], Vector3.Zero );
		var rotation = BlueprintShape.ReadRotation( obj["Rotation"] );
		var scale = BlueprintShape.ReadVector( obj["Scale"], Vector3.One );

		var world = placement.ToWorld( new Transform( position, rotation ) );
		world.Scale = scale;

		if ( !BlueprintPlacement.IsFinite( world ) ) return null;

		obj["Enabled"] = false;

		var go = new GameObject( false );
		try
		{
			go.Deserialize( obj, new GameObject.DeserializeOptions { TransformOverride = world, DisableScripts = true } );
			return go;
		}
		catch ( Exception )
		{
			go.DestroyImmediate();
			return null;
		}
	}

	// The component properties of one root that point at a root neither read yet nor in this slice.
	void FindForward( JsonObject obj, HashSet<int> slice, List<LaterValues> found )
	{
		if ( obj["Components"] is JsonArray components )
		{
			foreach ( var item in components )
			{
				if ( item is not JsonObject component ) continue;

				var names = component.Where( x => PointsAhead( x.Value, slice ) ).Select( x => x.Key ).ToList();
				if ( names.Count > 0 ) found.Add( new LaterValues { Component = component, Names = names } );
			}
		}

		if ( obj["Children"] is not JsonArray children ) return;

		foreach ( var child in children )
		{
			if ( child is JsonObject childObject ) FindForward( childObject, slice, found );
		}
	}

	bool PointsAhead( JsonNode node, HashSet<int> slice )
	{
		if ( node is JsonArray array ) return array.Any( x => PointsAhead( x, slice ) );
		if ( node is not JsonObject obj ) return false;

		if ( obj["_type"] is not null && BlueprintSanitizer.ReadGuid( obj["go"] ) is { } id )
		{
			var root = Clusters.RootOf( id );
			return root >= 0 && !byIndex[root].IsValid() && !slice.Contains( root );
		}

		return obj.Any( x => PointsAhead( x.Value, slice ) );
	}

	// Every root is in and still switched off: give each component the references held back.
	void Reconnect()
	{
		foreach ( var values in later )
		{
			if ( !values.Root.IsValid() ) continue;

			var component = values.Root.GetComponentsInChildren<Component>( true, true )
				.FirstOrDefault( x => x.Id == values.Id );
			// Stripped constraints are gone, and stay gone.
			if ( !component.IsValid() ) continue;

			values.Patch["__enabled"] = component.Enabled;
			component.DeserializeImmediately( values.Patch );
			CollectLinks( values.Root );
		}

		later.Clear();
	}

	// One component's held back properties: found before the ids are made fresh, taken out after.
	sealed class LaterValues
	{
		public JsonObject Component;
		public List<string> Names;
		public JsonObject Patch;
		public Guid Id;
		public GameObject Root;

		public void TakeOut()
		{
			// A rewritten id is a Guid in memory, whose text has quotes; the engine reads it back typed.
			Id = Guid.Parse( BlueprintSanitizer.ReadGuid( Component[BlueprintSanitizer.IdKey] ) );
			Patch = new JsonObject { [BlueprintSanitizer.IdKey] = JsonValue.Create( Id ) };
			if ( Component["__version"] is { } version ) Patch["__version"] = version.DeepClone();
			foreach ( var name in Names )
			{
				var value = Component[name];
				Component.Remove( name );
				Patch[name] = value;
			}
			Component = null;
		}
	}

	void SetOwner( GameObject root )
	{
		Ownable.Set( root, owner );
		root.Name = BlueprintOwners.HierarchyName( owner, root.Name, root: root );

		// Constraints can have their own owner, which takes priority over the root.
		foreach ( var child in root.GetComponentsInChildren<Ownable>( true, false ) )
			Ownable.Set( child.GameObject, owner );
	}

	/// <summary>
	/// How many objects, children included, root <paramref name="index"/> holds: what bringing it in costs.
	/// </summary>
	public int SizeOf( int index ) => index >= 0 && index < sizes.Count ? sizes[index] : 1;

	/// <summary>
	/// Brings up to <paramref name="count"/> more roots into the world (at least one), whatever their
	/// size, and finishes the paste after the last, re-sending every constrained root at once.
	/// Returns true once the paste is done.
	/// </summary>
	public bool Step( int count )
	{
		return Step( new BlueprintPasteBudget { Roots = Math.Max( 1, count ), Objects = int.MaxValue, Release = 0, AtLeastOne = true } );
	}

	/// <summary>
	/// One turn within <paramref name="budget"/>: brings in roots while their objects fit (always one
	/// when <see cref="BlueprintPasteBudget.AtLeastOne"/>), spending from it, then, once every root is in,
	/// switches the constraints on and re-sends a few roots. Returns true once the paste is done.
	/// An unread paste does nothing: the driver reads it first.
	/// </summary>
	public bool Step( BlueprintPasteBudget budget )
	{
		try { return Advance( budget ); }
		catch ( Exception e )
		{
			Fail( e );
			return true;
		}
	}

	bool Advance( BlueprintPasteBudget budget )
	{
		if ( StopIfExpired() ) return true;
		if ( !IsPrepared ) return false;
		if ( StopIfDenied() ) return true;

		// Its undo ran while it was still coming in: the bundle handed every root to removal, so nothing
		// more is switched on and the paste ends cancelled.
		if ( Bundle is { IsRemoved: true } )
		{
			Cancel();
			budget.Items++;
			return true;
		}

		// Building block models are built over the next frames first, as Sandbox's Duplicator does,
		// so bringing the blocks in doesn't stall a frame.
		if ( Warmup is not null )
		{
			if ( !Warmup.IsCompleted ) return false;
			var ready = Warmup.IsCompletedSuccessfully && CheckModels( budget );
			if ( StopIfExpired() ) return true;
			if ( !ready )
			{
				Cancel();
				budget.Items++;
				return true;
			}
			if ( checkedKeys < warmKeys.Count )
			{
				budget.Items++;
				return false;
			}
			DropWarmup();
			// The driver charged this turn as model readiness. Admit spawning separately
			// so it gets a fresh pressure and budget check, even for a cached recipe.
			if ( budget.OneItem )
			{
				budget.Items++;
				return false;
			}
		}

		if ( !releasing )
		{
			var roots = 0;
			while ( Spawned < Roots.Count && budget.Rooted < budget.Roots )
			{
				var size = SizeOf( Spawned );
				var first = roots == 0 && budget.AtLeastOne;
				if ( !first && size > budget.Objects ) break;
				if ( roots > 0 && BlueprintClock.Now() >= budget.DeadlineMs ) break;

				// A root removed or waiting for removal (its paste was undone) is never switched on.
				if ( StopIfExpired() ) return true;
				var go = Roots[Spawned++];
				if ( !go.IsValid() || go.IsDestroyed || BlueprintRemoval.IsPending( go ) ) continue;

				if ( StopIfDenied() ) return true;
				go.NetworkSpawn( true, null );
				roots++;
				budget.Rooted++;
				budget.Spend( size );
				if ( StopIfExpired() ) return true;

				// Without a network session there's nothing to spawn on, but the object still comes in.
				if ( StopIfDenied() ) return true;
				if ( !go.Enabled ) go.Enabled = true;
				if ( StopIfExpired() ) return true;
			}

			if ( roots > 0 ) budget.Items++;
			if ( Spawned < Roots.Count ) return false;

			// Under the runner, switching the constraints on is an item of its own.
			if ( budget.OneItem && roots > 0 ) return false;

			if ( StopIfExpired() ) return true;
			if ( StopIfDenied() ) return true;
			BlueprintConstraints.Enable( deferredObjects, deferredComponents, refresh );
			if ( StopIfExpired() ) return true;

			// Roots linked or wired to another root are re-sent too, each once, so clients that got a link
			// before the root it points at see it whole.
			var seen = new HashSet<GameObject>( refresh );
			foreach ( var root in linked )
			{
				if ( root.IsValid() && !root.IsDestroyed && seen.Add( root ) ) refresh.Add( root );
			}

			linked.Clear();
			// Refreshing a parent does not resend its independently spawned ManualLink stamps.
			// Keep the parent order, sharing both deduplication and the release budget.
			firstLinkChild = refresh.Count;
			if ( linkParents is not null )
			{
				foreach ( var pair in linkParents )
				{
					var child = pair.Key;
					if ( child.IsValid() && !child.IsDestroyed && child.IsNetworkRoot &&
						child.Root == pair.Value && seen.Add( child ) ) refresh.Add( child );
				}
			}
			if ( StopIfExpired() ) return true;
			releasing = true;
			budget.Items++;
			if ( budget.OneItem && refresh.Count > 0 ) return false;
		}

		var limit = budget.Release <= 0 ? int.MaxValue : budget.Release - budget.Released;
		var sent = 0;
		while ( refreshed < refresh.Count && limit > 0 )
		{
			if ( sent > 0 && BlueprintClock.Now() >= budget.DeadlineMs ) break;

			if ( StopIfExpired() ) return true;
			var target = refresh[refreshed];
			if ( linkParents is null || refreshed < firstLinkChild || (target.IsValid() && !target.IsDestroyed &&
				target.IsNetworkRoot && target.Root == linkParents[target] && !BlueprintRemoval.IsPending( target )) )
				BlueprintConstraints.Refresh( target );
			refreshed++;
			limit--;
			sent++;
			budget.Released++;
		}

		if ( sent > 0 ) budget.Items++;
		if ( StopIfExpired() ) return true;
		if ( refreshed >= refresh.Count )
		{
			if ( itemRevision != BlueprintGameItems.Revision() && StopIfDenied() ) return true;
			Finish();
		}
		return IsDone;
	}

	/// <summary>
	/// Reads and runs the paste immediately unless native model builds are still pending.
	/// </summary>
	public void RunToEnd()
	{
		if ( !IsDone && !IsPrepared && Prepare() is not null ) return;

		Step( int.MaxValue );
	}

	/// <summary>
	/// Building block models still being built before the paste may bring objects in, or null.
	/// Completes false if the scene shut down first, which cancels the paste.
	/// </summary>
	public System.Threading.Tasks.Task<bool> Warmup { get; private set; }
	BuilderBuildQueue warmQueue;
	List<BuilderShapeKey> warmKeys;
	int checkedKeys;

	public void StartWarmup( BuilderBuildQueue queue, HashSet<BuilderShapeKey> keys )
	{
		if ( StopIfExpired() ) return;
		checkedKeys = 0;
		warmQueue = queue;
		warmKeys = keys.ToList();
		Warmup = queue.Prewarm( warmKeys );
	}

	// Breen cannot read Task<bool>.Result. BuilderBuildQueue only completes false
	// on disposal. Require its original live scene and queue, and the same cache
	// condition as the queue's AllCached, before bringing in the first root.
	bool CheckModels( BlueprintPasteBudget budget )
	{
		if ( !scene.IsValid() || scene.IsDestroyed || warmQueue is null ||
			scene.GetSystem<BuilderBuildQueue>() != warmQueue || warmKeys is null ) return false;
		// Resume a long verification on the next turn without consuming spawn allowance.
		var first = checkedKeys;
		while ( checkedKeys < warmKeys.Count )
		{
			if ( checkedKeys > first && BlueprintClock.Now() >= Math.Min( budget.DeadlineMs, ExpiresAtMs ) ) break;
			if ( !BuilderModelCache.Contains( warmKeys[checkedKeys] ) ) return false;
			checkedKeys++;
		}
		return true;
	}

	void DropWarmup()
	{
		Warmup = null;
		warmQueue = null;
		warmKeys = null;
	}

	void Finish()
	{
		linkParents = null;
		// Roots waiting for removal count as gone.
		var gone = !Roots.Any( x => x.IsValid() && !x.IsDestroyed && !BlueprintRemoval.IsPending( x ) );
		if ( StopIfExpired() ) return;
		Admission = null;
		IsCancelled = gone;
		IsDone = true;
	}

	/// <summary>
	/// Stops the paste and queues its roots for removal
	/// (<see cref="BlueprintPasteDriver.RemoveRoots"/>), which hides them at once.
	/// </summary>
	public void Cancel()
	{
		if ( IsDone ) return;
		Admission = null;
		IsCancelled = true;
		IsDone = true;
		linkParents = null;
		DropWarmup();
		BlueprintPasteDriver.RemoveRoots( scene, Roots, OwnerId, false );
	}

	/// <summary>
	/// The largest distance from <paramref name="point"/> to any object the paste made, children
	/// included, in world units. 0 when it made nothing, and infinity when an object or the point isn't
	/// at a real position (NaN or infinite), so a reach check refuses it.
	/// </summary>
	public float FarthestFrom( Vector3 point )
	{
		var farthest = 0f;
		foreach ( var root in Roots )
		{
			if ( !root.IsValid() ) continue;

			foreach ( var go in root.GetAllObjects( false ) )
			{
				var distance = go.WorldPosition.Distance( point );
				if ( !float.IsFinite( distance ) ) return float.PositiveInfinity;
				if ( distance > farthest ) farthest = distance;
			}
		}

		return farthest;
	}

	/// <summary>
	/// True when every object the paste made, children included, has a real (finite) position,
	/// rotation and scale.
	/// </summary>
	public bool IsFinite()
	{
		foreach ( var root in Roots )
		{
			if ( !root.IsValid() ) continue;

			foreach ( var go in root.GetAllObjects( false ) )
			{
				if ( !BlueprintPlacement.IsFinite( go.WorldTransform ) ) return false;
			}
		}

		return true;
	}

	/// <summary>
	/// The largest world scale along any axis of any object the paste made, children included.
	/// 0 when it made nothing, and infinity for a scale that isn't a real number.
	/// </summary>
	public float LargestScale()
	{
		var largest = 0f;
		foreach ( var root in Roots )
		{
			if ( !root.IsValid() ) continue;

			foreach ( var go in root.GetAllObjects( false ) )
			{
				var scale = go.WorldScale;
				if ( !BlueprintPlacement.IsFinite( scale ) ) return float.PositiveInfinity;
				largest = Math.Max( largest, Math.Max( Math.Abs( scale.x ), Math.Max( Math.Abs( scale.y ), Math.Abs( scale.z ) ) ) );
			}
		}

		return largest;
	}

	/// <summary>
	/// Queues the roots of a refused, prepared paste before they reach the network.
	/// </summary>
	public void Discard()
	{
		if ( IsDone ) return;
		Admission = null;
		linkParents = null;
		DropWarmup();
		BlueprintPasteDriver.RemoveRoots( scene, Roots, OwnerId, true );
		Roots.Clear();
		sizes.Clear();
		IsCancelled = true;
		IsDone = true;
	}
}
