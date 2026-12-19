/// <summary>
/// Test helpers: source props to stack from and cleanup. Test-only, never published.
/// </summary>
public static class StackFixture
{
	/// <summary>
	/// Where test props go: high above the map so they don't touch anything.
	/// </summary>
	public static readonly Vector3 Origin = new Vector3( 0, 0, 8000 );

	/// <summary>
	/// A cube prop with a box collider and a body, at <paramref name="position"/>, not networked.
	/// </summary>
	public static GameObject Prop( Vector3 position, Rotation rotation )
	{
		var go = new GameObject( false, "stack_test_source" );
		go.Tags.Add( "removable" );
		go.WorldTransform = new Transform( position, rotation );

		var prop = go.AddComponent<Prop>();
		prop.Model = Model.Cube;

		var bounds = Model.Cube.Bounds;
		var collider = go.AddComponent<BoxCollider>();
		collider.Scale = bounds.Size;
		collider.Center = bounds.Center;
		var body = go.AddComponent<Rigidbody>();
		body.MotionEnabled = false;

		go.Enabled = true;
		return go;
	}

	/// <summary>
	/// A cube prop at the test origin.
	/// </summary>
	public static GameObject Prop() => Prop( Origin, Rotation.Identity );

	/// <summary>
	/// A request with everything off except what the test sets.
	/// </summary>
	public static StackRequest Request( int count ) => new StackRequest { Count = count };

	/// <summary>
	/// Destroys every valid object in <paramref name="objects"/> right away.
	/// </summary>
	public static void Destroy( IEnumerable<GameObject> objects )
	{
		foreach ( var go in objects.ToList() )
			if ( go.IsValid() ) go.DestroyImmediate();
	}

	/// <summary>
	/// Destroys one object right away, if valid.
	/// </summary>
	public static void Destroy( GameObject go )
	{
		if ( go.IsValid() ) go.DestroyImmediate();
	}

	/// <summary>
	/// Runs a job to the end, at most <paramref name="maxSteps"/> steps of <paramref name="perStep"/>.
	/// </summary>
	public static void Run( StackJob job, int perStep = 100, int maxSteps = 1000 )
	{
		for ( int i = 0; i < maxSteps && !job.Done; i++ )
			job.Step( perStep );
	}

	/// <summary>
	/// A job for <paramref name="source"/> owned by the local connection, its placements worked out
	/// the way the host does.
	/// </summary>
	public static StackJob Job( GameObject source, StackRequest request, StackJobEvents events = null )
		=> new StackJob( Connection.Local, source, request, StackServerHost.Placements( source, request ), events );

	/// <summary>
	/// Puts the host's Stack state back to a clean slate: no jobs, no player state, default policy, no
	/// test overrides.
	/// </summary>
	public static void ResetHost()
	{
		StackServerHost.Clear( Game.ActiveScene );
		StackServerHost.Policy().Reset();
		StackServerHost.State().SandboxLimitsApply = null;
		StackServerHost.State().CountOrphans = null;
	}
}
