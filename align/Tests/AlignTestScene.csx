/// <summary>
/// Test helper: makes and cleans up the objects Align's play-mode tests work on. Not a test itself
/// (the runner only calls classes whose name ends in Tests).
/// All tests run in one frame as the local player, so while a scene is in use the request rate
/// limit is off (a test of the limit turns it back on); <see cref="Clean"/> restores it.
/// </summary>
public sealed class AlignTestScene
{
	readonly List<GameObject> made = new();
	readonly int rateLimit;

	public AlignTestScene()
	{
		var policy = AlignServerHost.Policy();
		rateLimit = policy.MaxRequestsPerSecond;
		policy.MaxRequestsPerSecond = 0;
		AlignServerHost.Rate().Clear();
	}

	/// <summary>
	/// A dev box at <paramref name="position"/>, turned by <paramref name="rotation"/>.
	/// </summary>
	public GameObject Box( Vector3 position, Rotation rotation )
	{
		var go = new GameObject( true, "align_test_box" );
		go.WorldTransform = new Transform( position, rotation );
		go.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
		made.Add( go );
		return go;
	}

	/// <summary>
	/// A dev box at <paramref name="position"/>, not turned.
	/// </summary>
	public GameObject Box( Vector3 position ) => Box( position, Rotation.Identity );

	/// <summary>
	/// A citizen model, which has bones and attachments.
	/// </summary>
	public GameObject Citizen( Vector3 position )
	{
		var go = new GameObject( true, "align_test_citizen" );
		go.WorldPosition = position;
		go.AddComponent<SkinnedModelRenderer>().Model = Model.Load( "models/citizen/citizen.vmdl" );
		made.Add( go );
		return go;
	}

	/// <summary>
	/// An empty object tagged as part of the map.
	/// </summary>
	public GameObject World()
	{
		var go = new GameObject( true, "align_test_world" );
		go.Tags.Add( "world" );
		made.Add( go );
		return go;
	}

	/// <summary>
	/// A pick request for a click at world <paramref name="hit"/> on <paramref name="target"/>, with
	/// the surface facing <paramref name="normal"/>, from eyes just above the hit.
	/// </summary>
	public static AlignPickRequest Click( AlignConstructSet set, AlignPickMode mode, GameObject target, Vector3 hit, Vector3 normal )
	{
		var world = new Transform( hit, Rotation.LookAt( normal ) );
		return new AlignPickRequest
		{
			Mode = mode,
			Target = target,
			LocalHit = target.IsValid() ? target.WorldTransform.ToLocal( world ) : world,
			Eye = hit + Vector3.Up * 64f,
			Constructs = set
		};
	}

	/// <summary>
	/// Picks through the host hook as the local player. Returns null or the refusal.
	/// </summary>
	public static string Pick( AlignConstructSet set, AlignPickMode mode, GameObject target, Vector3 hit, Vector3 normal )
	{
		return AlignHost.Hooks().Pick( Connection.Local, Click( set, mode, target, hit, normal ) );
	}

	/// <summary>
	/// Adds a world-fixed construct straight to the set.
	/// </summary>
	public static AlignConstruct Add( AlignConstructSet set, AlignConstructKind kind, Vector3 origin, Vector3 direction )
	{
		var construct = AlignConstruct.Create( kind, AlignPickMode.HitPosition, null, origin, direction );
		set.Add( construct );
		return construct;
	}

	/// <summary>
	/// Removes the objects this test made, and every undo marker and their root (the harness has no
	/// real play), right away, and puts the rate limit back as it was.
	/// </summary>
	public void Clean()
	{
		AlignServerHost.Policy().MaxRequestsPerSecond = rateLimit;
		AlignServerHost.Rate().Clear();

		foreach ( var go in made )
		{
			if ( go.IsValid() ) go.DestroyImmediate();
		}

		made.Clear();
		AlignServerHost.Undo().Clear();

		var scene = Game.ActiveScene;
		if ( scene is null ) return;

		foreach ( var marker in scene.GetAll<AlignUndoMarker>().ToList() )
		{
			if ( marker.IsValid() ) marker.GameObject.DestroyImmediate();
		}
	}
}
