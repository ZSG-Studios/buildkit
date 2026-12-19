//
// Host only. One paste, in two parts. Prepare reads every object switched off and off the network
// (so references between them resolve, as in Sandbox's Duplicator), checks them against the blocklist,
// strips constraints or freezes bodies if asked, and sets the owner. Step then brings a few roots
// onto the network per tick. Constraints wait until every body is in, then switch on together.
//

using System.Text.Json.Nodes;

/// <summary>
/// A queued paste of one blueprint.
/// </summary>
public sealed class BlueprintPasteJob
{
	readonly Scene scene;
	readonly Connection owner;
	readonly JsonArray objects;
	readonly Transform placement;
	readonly bool frozen;
	readonly bool keepConstraints;
	readonly List<GameObject> deferredObjects = new();
	readonly List<Component> deferredComponents = new();

	/// <summary>
	/// Every root the paste creates, in blueprint order.
	/// </summary>
	public List<GameObject> Roots { get; private set; } = new();

	/// <summary>
	/// How many roots are in the world so far.
	/// </summary>
	public int Spawned { get; private set; }

	/// <summary>
	/// How many roots the paste creates.
	/// </summary>
	public int Total => Roots.Count;

	/// <summary>
	/// True once the paste finished or was cancelled.
	/// </summary>
	public bool IsDone { get; private set; }

	/// <summary>
	/// True when the paste was cancelled, or every object it made was removed before it finished.
	/// </summary>
	public bool IsCancelled { get; private set; }

	/// <summary>
	/// A paste of <paramref name="blueprint"/>'s objects (copied, the blueprint is left alone) placed at
	/// <paramref name="at"/> and owned by <paramref name="pastedBy"/>.
	/// </summary>
	public BlueprintPasteJob( Scene scene, Connection pastedBy, BlueprintData blueprint, Transform at, bool frozen, bool keepConstraints )
	{
		this.scene = scene;
		owner = pastedBy;
		objects = blueprint?.Objects?.DeepClone().AsArray();
		placement = at;
		this.frozen = frozen;
		this.keepConstraints = keepConstraints;
	}

	/// <summary>
	/// Reads every object, switched off. Returns null, or a refusal reason code after removing
	/// whatever it read.
	/// </summary>
	public string Prepare()
	{
		if ( objects is null || objects.Count == 0 ) return "blueprint.refuse.empty";
		if ( !scene.IsValid() ) return "blueprint.refuse.unavailable";

		BlueprintSanitizer.Prepare( objects, scene );

		using ( scene.BatchGroup() )
		{
			foreach ( var entry in objects )
			{
				if ( entry is not JsonObject obj ) continue;

				var go = Read( obj );
				if ( go is null )
				{
					// An object the engine wouldn't read (a NaN or infinite transform throws): not a blueprint.
					Discard();
					return "blueprint.refuse.bad_file";
				}

				Roots.Add( go );
			}
		}

		Roots.RemoveAll( x => !x.IsValid() );
		if ( BlueprintBlocklist.FindBlocked( Roots ) is not null )
		{
			Discard();
			return "blueprint.refuse.blocked";
		}

		foreach ( var root in Roots )
		{
			if ( !keepConstraints ) BlueprintConstraints.Strip( root );
			if ( frozen ) BlueprintConstraints.Freeze( root );
			BlueprintConstraints.Defer( root, deferredObjects, deferredComponents );
			SetOwner( root );
		}

		if ( Roots.Count == 0 )
		{
			IsDone = true;
			return "blueprint.refuse.empty";
		}

		return null;
	}

	GameObject Read( JsonObject obj )
	{
		var position = ReadVector( obj["Position"], Vector3.Zero );
		var rotation = ReadRotation( obj["Rotation"] );
		var scale = ReadVector( obj["Scale"], Vector3.One );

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

	// Transforms are written as "x,y,z" and "x,y,z,w" strings.
	static Vector3 ReadVector( JsonNode node, Vector3 fallback )
	{
		if ( node is null ) return fallback;

		try
		{
			return Vector3.Parse( node.ToString() );
		}
		catch ( Exception )
		{
			return fallback;
		}
	}

	static Rotation ReadRotation( JsonNode node )
	{
		if ( node is null ) return Rotation.Identity;

		try
		{
			return Rotation.Parse( node.ToString() );
		}
		catch ( Exception )
		{
			return Rotation.Identity;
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
	/// Brings up to <paramref name="count"/> more roots into the world, and finishes the paste after the
	/// last. Returns true once the paste is done.
	/// </summary>
	public bool Step( int count )
	{
		if ( IsDone ) return true;

		// Building block models are built over the next frames first, as Sandbox's Duplicator does,
		// so bringing the blocks in doesn't stall a frame.
		if ( Warmup is { IsCompleted: false } ) return false;
		if ( Warmup is not null && !(Warmup.IsCompletedSuccessfully && Warmup.Result) )
		{
			Cancel();
			return true;
		}

		var limit = Math.Max( 1, count );
		while ( limit > 0 && Spawned < Roots.Count )
		{
			var go = Roots[Spawned++];
			if ( !go.IsValid() || go.IsDestroyed ) continue;

			go.NetworkSpawn( true, null );

			// Without a network session there's nothing to spawn on, but the object still comes in.
			if ( !go.Enabled ) go.Enabled = true;
			limit--;
		}

		if ( Spawned >= Roots.Count ) Finish();
		return IsDone;
	}

	/// <summary>
	/// Runs the paste to the end at once.
	/// </summary>
	public void RunToEnd()
	{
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
		BlueprintConstraints.Release( deferredObjects, deferredComponents );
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
		IsCancelled = true;
		IsDone = true;
	}
}
