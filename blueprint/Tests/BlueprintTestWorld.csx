/// <summary>
/// Test-only helper: builds props, links and welds in their own lane of the world near the local
/// player, runs Blueprint's host hooks as the local connection, and removes everything afterwards.
/// Each test uses a different lane so area selections never see another test's objects.
/// </summary>
public sealed class BlueprintTestWorld
{
	readonly List<GameObject> made = new();

	/// <summary>
	/// The centre of this test's lane.
	/// </summary>
	public Vector3 Base { get; set; }

	/// <summary>
	/// The connection every request comes from: the host's own.
	/// </summary>
	public Connection Caller => Connection.Local;

	/// <summary>
	/// The local player.
	/// </summary>
	public Player Player => Player.FindLocalPlayer();

	/// <summary>
	/// A clean lane: no Blueprint state for the caller, default policy without the paste cooldown.
	/// </summary>
	public BlueprintTestWorld( int lane )
	{
		var player = Player.FindLocalPlayer();
		var origin = player.IsValid() ? player.WorldPosition : Vector3.Zero;
		Base = origin + new Vector3( 300f, lane * 600f, 1200f );

		BlueprintPasteRunner.StopAll( Game.ActiveScene );
		BlueprintSessions.Forget( Connection.Local );
		BlueprintPolicy.Current().Reset();
		BlueprintPolicy.Current().PasteCooldown = 0f;
	}

	/// <summary>
	/// A spawned-looking prop (cube model, box collider, moving body, owned by the caller) at
	/// <paramref name="offset"/> from <see cref="Base"/>.
	/// </summary>
	public GameObject Prop( Vector3 offset, string name = "blueprint_test_prop" )
	{
		var go = Loose( offset, name );
		Ownable.Set( go, Caller );
		return go;
	}

	/// <summary>
	/// Like <see cref="Prop"/> but with no owner record, as map props have.
	/// </summary>
	public GameObject Loose( Vector3 offset, string name = "blueprint_test_loose" )
	{
		var go = new GameObject( true, name );
		go.WorldPosition = Base + offset;
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = new Vector3( 50f, 50f, 50f );
		go.AddComponent<Rigidbody>();
		made.Add( go );
		return go;
	}

	/// <summary>
	/// A ManualLink pair between two roots, the way Sandbox wires them. Returns both link objects.
	/// </summary>
	public GameObject[] Link( GameObject first, GameObject second )
	{
		var firstLink = new GameObject( first, false, "link" );
		var secondLink = new GameObject( second, false, "link" );
		firstLink.AddComponent<ManualLink>().Body = secondLink;
		secondLink.AddComponent<ManualLink>().Body = firstLink;
		firstLink.Enabled = true;
		secondLink.Enabled = true;
		return new[] { firstLink, secondLink };
	}

	/// <summary>
	/// A weld between two roots, the way Sandbox's weld tool builds one: a joint object under the first,
	/// an anchor under the second, both tagged "constraint". Returns the joint.
	/// </summary>
	public FixedJoint Weld( GameObject first, GameObject second )
	{
		var anchor = new GameObject( second, false, "weld" );
		anchor.Tags.Add( "constraint" );

		var holder = new GameObject( first, false, "weld" );
		holder.Tags.Add( "constraint" );
		var joint = holder.AddComponent<FixedJoint>();
		joint.Body = anchor;

		anchor.Enabled = true;
		holder.Enabled = true;
		return joint;
	}

	/// <summary>
	/// Copies through the host hook, aimed at <paramref name="target"/>'s position.
	/// </summary>
	public BlueprintResult Copy( GameObject target, float yaw = 0f )
	{
		return BlueprintHost.Hooks().Copy( new BlueprintCopyRequest
		{
			Caller = Caller,
			Target = target,
			Point = target.IsValid() ? target.WorldPosition : Base,
			Yaw = yaw,
			Mode = BlueprintSelectMode.Connected
		} );
	}

	/// <summary>
	/// Copies an area through the host hook.
	/// </summary>
	public BlueprintResult CopyArea( Vector3 offset, float size, bool connected )
	{
		return BlueprintHost.Hooks().Copy( new BlueprintCopyRequest
		{
			Caller = Caller,
			Point = Base + offset,
			Mode = BlueprintSelectMode.Area,
			AreaSize = size,
			AreaConnected = connected
		} );
	}

	/// <summary>
	/// A paste request at <paramref name="offset"/> from <see cref="Base"/>, frozen and keeping constraints.
	/// </summary>
	public BlueprintPasteRequest PasteAt( Vector3 offset, float yaw = 0f )
	{
		return new BlueprintPasteRequest { Caller = Caller, Player = Player, Point = Base + offset, Yaw = yaw };
	}

	/// <summary>
	/// Pastes through the host hook and remembers what it creates for cleanup.
	/// </summary>
	public BlueprintResult Paste( BlueprintPasteRequest request )
	{
		var result = BlueprintHost.Hooks().Paste( request );
		if ( Job is { } job ) made.AddRange( job.Roots );
		return result;
	}

	/// <summary>
	/// The caller's current paste job on the host.
	/// </summary>
	public BlueprintPasteJob Job => BlueprintSessions.For( Caller )?.Job;

	/// <summary>
	/// Remembers <paramref name="objects"/> for cleanup.
	/// </summary>
	public void Track( IEnumerable<GameObject> objects ) => made.AddRange( objects );

	/// <summary>
	/// Removes everything this test made and resets Blueprint's state.
	/// </summary>
	public void Clean()
	{
		BlueprintPasteRunner.StopAll( Game.ActiveScene );
		BlueprintSessions.Forget( Caller );
		BlueprintPolicy.Current().Reset();

		foreach ( var go in made )
		{
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
		}

		made.Clear();
	}
}
