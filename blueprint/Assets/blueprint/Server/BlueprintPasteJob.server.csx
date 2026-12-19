//
// Host only. One paste, in stages. Prepare reads every object switched off and off the network, in one
// batch so references between them resolve (as in Sandbox's Duplicator), checks them against the
// blocklist, strips constraints or freezes bodies if asked, and sets the owner. Step then brings roots
// onto the network within a budget of objects per tick. Constraints wait until every body is in, then
// switch on together, and the roots holding them are re-sent to clients a few per tick.
// BlueprintPasteDriver decides when each stage runs; Step( n ) and RunToEnd run a paste by hand.
//

using System.Text.Json.Nodes;

/// <summary>
/// A queued paste of one blueprint.
/// </summary>
public sealed class BlueprintPasteJob
{
	readonly Scene scene;
	readonly Connection owner;
	readonly JsonArray source;
	readonly int totalObjects;
	readonly Transform placement;
	readonly bool frozen;
	readonly bool keepConstraints;
	readonly List<GameObject> deferredObjects = new();
	readonly List<Component> deferredComponents = new();
	readonly List<int> sizes = new();
	readonly List<GameObject> refresh = new();
	int refreshed;
	bool releasing;

	/// <summary>
	/// Every root the paste creates, in blueprint order. Empty until the paste is read.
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
	/// True once the paste finished or was cancelled.
	/// </summary>
	public bool IsDone { get; private set; }

	/// <summary>
	/// True when the paste was cancelled, or every object it made was removed before it finished.
	/// </summary>
	public bool IsCancelled { get; private set; }

	/// <summary>
	/// The object ids the blueprint holds (see <see cref="BlueprintSanitizer.CollectIds"/>), kept with
	/// the held blueprint so each paste doesn't collect them again; null to collect them in Prepare.
	/// </summary>
	public List<string> Ids { get; set; }

	/// <summary>
	/// What the host does once the paste is read: its checks, undo and spawn events. Returns null, or a
	/// refusal that discards the paste. Set by <see cref="BlueprintServerHost"/>.
	/// </summary>
	public System.Func<BlueprintPasteJob, string> OnPrepared { get; set; }

	/// <summary>
	/// The refusal that ended a paste read on a later tick, or null.
	/// </summary>
	public string Refusal { get; set; }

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
		totalObjects = blueprint?.TotalObjects ?? 0;
		placement = at;
		this.frozen = frozen;
		this.keepConstraints = keepConstraints;
	}

	/// <summary>
	/// Reads every object, switched off, in one batch, then runs <see cref="OnPrepared"/>. Returns
	/// null, or a refusal reason code after removing whatever it read.
	/// </summary>
	public string Prepare()
	{
		if ( IsDone ) return Refusal ?? "blueprint.refuse.empty";
		if ( IsPrepared ) return null;
		if ( source is null || source.Count == 0 ) return Refuse( "blueprint.refuse.empty" );
		if ( !scene.IsValid() ) return Refuse( "blueprint.refuse.unavailable" );

		var ids = BlueprintSanitizer.FreshIds( Ids ?? BlueprintSanitizer.CollectIds( source ) );

		// References outside the paste are checked against the tick's shared snapshot of the scene's ids.
		var sceneIds = BlueprintPasteDriver.Find( scene )?.SceneIds ?? new BlueprintSceneIds( scene );

		using ( scene.BatchGroup() )
		{
			foreach ( var entry in source )
			{
				if ( entry is not JsonObject original ) continue;

				// Each root is copied and rewritten on its own: the held blueprint stays as it is.
				var obj = original.DeepClone().AsObject();
				BlueprintSanitizer.Rewrite( obj, ids, sceneIds );

				var go = Read( obj );
				if ( go is null )
				{
					// An object the engine wouldn't read (a NaN or infinite transform throws): not a blueprint.
					Discard();
					return Refuse( "blueprint.refuse.bad_file" );
				}

				Roots.Add( go );
				sizes.Add( CountObjects( obj ) );
			}
		}

		for ( var i = Roots.Count - 1; i >= 0; i-- )
		{
			if ( Roots[i].IsValid() ) continue;
			Roots.RemoveAt( i );
			sizes.RemoveAt( i );
		}

		if ( BlueprintBlocklist.FindBlocked( Roots ) is not null )
		{
			Discard();
			return Refuse( "blueprint.refuse.blocked" );
		}

		foreach ( var root in Roots )
		{
			if ( !keepConstraints ) BlueprintConstraints.Strip( root );
			if ( frozen ) BlueprintConstraints.Freeze( root );
			BlueprintConstraints.Defer( root, deferredObjects, deferredComponents );
			SetOwner( root );
		}

		if ( Roots.Count == 0 ) return Refuse( "blueprint.refuse.empty" );

		IsPrepared = true;
		var refused = OnPrepared?.Invoke( this );
		if ( refused is not null )
		{
			Discard();
			return Refuse( refused );
		}

		return null;
	}

	string Refuse( string reason )
	{
		Refusal = reason;
		IsCancelled = true;
		IsDone = true;
		return reason;
	}

	// One root entry and every child under it.
	static int CountObjects( JsonObject obj )
	{
		var count = 1;
		if ( obj["Children"] is not JsonArray children ) return count;

		foreach ( var child in children )
		{
			if ( child is JsonObject childObject ) count += CountObjects( childObject );
		}

		return count;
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

	void SetOwner( GameObject root )
	{
		Ownable.Set( root, owner );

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
		if ( IsDone ) return true;
		if ( !IsPrepared ) return false;

		// Building block models are built over the next frames first, as Sandbox's Duplicator does,
		// so bringing the blocks in doesn't stall a frame.
		if ( Warmup is { IsCompleted: false } ) return false;
		if ( Warmup is not null && !(Warmup.IsCompletedSuccessfully && Warmup.Result) )
		{
			Cancel();
			return true;
		}

		if ( !releasing )
		{
			var roots = 0;
			while ( Spawned < Roots.Count && roots < budget.Roots )
			{
				var size = SizeOf( Spawned );
				var first = roots == 0 && budget.AtLeastOne;
				if ( !first && size > budget.Objects ) break;

				var go = Roots[Spawned++];
				if ( !go.IsValid() || go.IsDestroyed ) continue;

				go.NetworkSpawn( true, null );

				// Without a network session there's nothing to spawn on, but the object still comes in.
				if ( !go.Enabled ) go.Enabled = true;
				roots++;
				budget.Spend( size );
			}

			if ( Spawned < Roots.Count ) return false;

			BlueprintConstraints.Enable( deferredObjects, deferredComponents, refresh );
			releasing = true;
		}

		var limit = budget.Release <= 0 ? int.MaxValue : budget.Release;
		while ( refreshed < refresh.Count && limit > 0 )
		{
			BlueprintConstraints.Refresh( refresh[refreshed++] );
			limit--;
		}

		if ( refreshed >= refresh.Count ) Finish();
		return IsDone;
	}

	/// <summary>
	/// Reads the paste if it isn't yet and runs it to the end at once.
	/// </summary>
	public void RunToEnd()
	{
		if ( !IsDone && !IsPrepared && Prepare() is not null ) return;

		Warmup = null;
		Step( int.MaxValue );
	}

	/// <summary>
	/// Building block models still being built before the paste may bring objects in, or null.
	/// Completes false if the scene shut down first, which cancels the paste.
	/// </summary>
	public System.Threading.Tasks.Task<bool> Warmup { get; set; }

	void Finish()
	{
		IsCancelled = !Roots.Any( x => x.IsValid() && !x.IsDestroyed );
		IsDone = true;
	}

	/// <summary>
	/// Stops the paste and removes everything it made.
	/// </summary>
	public void Cancel()
	{
		foreach ( var go in Roots )
		{
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
		}

		IsCancelled = true;
		IsDone = true;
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
	/// Removes everything a prepared paste read, at once. For a paste refused after
	/// <see cref="Prepare"/>: it never reached the world or the network.
	/// </summary>
	public void Discard()
	{
		foreach ( var go in Roots )
		{
			if ( go.IsValid() ) go.DestroyImmediate();
		}

		Roots.Clear();
		sizes.Clear();
		IsCancelled = true;
		IsDone = true;
	}
}
