/// <summary>
/// The group cap: a group of roots that refer to each other in a cycle is one strongly connected
/// component and can't be split across read slices, so a paste of one bigger than MaxGroupObjects
/// objects is refused with group_too_big before anything is read - also a single root holding more
/// objects than the cap, found during the walk without walking its whole tree. At the cap or under it
/// the cycle pastes whole (every link pointing at the pasted roots), and a host lifting the cap lets
/// the big cycle paste too. Held blueprints copied before a cap was lowered are refused at paste.
/// </summary>
public static class BlueprintGroupCapTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -7 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		try
		{
			Cycle( check, world, policy, scene );
			SingleRoot( check, world, policy );
			Lifted( check, world, policy, scene );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}

	// A blueprint of 25 linked roots in a cycle: 75 objects in all, one component, refused.
	static void Cycle( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < 25; i++ ) roots.Add( world.Prop( new Vector3( i * 60f, 0f, 0f ), "cap_cycle_prop" ) );
		for ( var i = 0; i < roots.Count; i++ ) world.Link( roots[i], roots[(i + 1) % roots.Count] );

		var origin = new Transform( roots[0].WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, origin ), origin ) );
		check.True( data is not null && data.Count == 25, "the cycle copies to a blueprint" );
		if ( data is null ) return;

		var clusters = BlueprintClusters.Find( data.Objects );
		check.Equal( 1, clusters.Groups.Count, "the cycle is one component" );
		check.True( clusters.Largest > policy.MaxGroupObjects, $"the component holds {clusters.Largest} objects, past the cap of {policy.MaxGroupObjects}" );

		var job = new BlueprintPasteJob( scene, world.Caller, data, new Transform( world.Base + new Vector3( 0f, 0f, 300f ) ), true, true );
		check.Equal( "blueprint.refuse.group_too_big", job.Prepare(), "a cycle past the cap is refused with group_too_big" );
		check.True( job.IsCancelled && job.Roots.Count == 0, "and nothing was read" );

		// A cycle of 8 roots holds exactly the cap (each root carries its two link ends): it is refused
		// no more, and pastes whole.
		var small = new List<GameObject>();
		for ( var i = 0; i < 8; i++ ) small.Add( world.Prop( new Vector3( i * 60f, 300f, 0f ), "cap_small_cycle_prop" ) );
		for ( var i = 0; i < small.Count; i++ ) world.Link( small[i], small[(i + 1) % small.Count] );

		var smallOrigin = new Transform( small[0].WorldPosition );
		var smallData = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( small, smallOrigin ), smallOrigin ) );
		check.True( smallData is not null, "the small cycle copies" );
		if ( smallData is null ) return;

		var smallClusters = BlueprintClusters.Find( smallData.Objects );
		check.Equal( 1, smallClusters.Groups.Count, "the small cycle is one component too" );
		check.Equal( policy.MaxGroupObjects, smallClusters.Largest, "holding exactly the cap" );

		var okJob = new BlueprintPasteJob( scene, world.Caller, smallData, new Transform( world.Base + new Vector3( 0f, 300f, 400f ) ), true, true );
		check.Equal( null, okJob.Prepare(), "a cycle at the cap is read" );
		world.Track( okJob.Roots );
		check.Equal( 8, okJob.Roots.Count, "every root is read" );
		okJob.RunToEnd();
		check.True( okJob.IsDone && !okJob.IsCancelled, "and pastes" );

		var pasted = new HashSet<GameObject>( okJob.Roots );
		var links = okJob.Roots.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
		check.True( links.Count == 16 && links.All( x => x.Body.IsValid() && pasted.Contains( x.Body.Root ) ), "every link end points at the pasted roots" );
	}

	// One root with 40 children is found past the cap during the walk, without walking them all.
	static void SingleRoot( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy )
	{
		var big = world.Prop( new Vector3( 0f, 600f, 0f ), "cap_big_root_prop" );
		for ( var i = 0; i < 40; i++ ) new GameObject( big, false, "cap_big_root_child" );

		var origin = new Transform( big.WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { big }, origin ), origin ) );
		check.True( data is not null && data.TotalObjects == 41, "the root and its 40 children" );
		if ( data is null ) return;

		// The walk counts only to the cap plus one before refusing.
		var clusters = new BlueprintClusters { GroupCap = policy.MaxGroupObjects };
		check.True( clusters.Step( data.Objects, null ), "the walk stops early" );
		check.True( clusters.TooBig, "a root alone past the cap is marked too big" );
		check.True( clusters.Walked == 0, "and nothing else was walked" );

		var job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base + new Vector3( 0f, 600f, 300f ) ), true, true );
		check.Equal( "blueprint.refuse.group_too_big", job.Prepare(), "it is refused at paste too" );
		check.True( job.IsCancelled && job.Roots.Count == 0, "and nothing was read" );
	}

	// A cap lifted (0 or less) lets the big cycle paste; the check follows the policy at paste time.
	static void Lifted( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < 25; i++ ) roots.Add( world.Prop( new Vector3( i * 60f, 900f, 0f ), "cap_lifted_prop" ) );
		for ( var i = 0; i < roots.Count; i++ ) world.Link( roots[i], roots[(i + 1) % roots.Count] );

		var origin = new Transform( roots[0].WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, origin ), origin ) );
		if ( data is null ) return;

		policy.MaxGroupObjects = 0;
		var job = new BlueprintPasteJob( scene, world.Caller, data, new Transform( world.Base + new Vector3( 0f, 900f, 400f ) ), true, true );
		check.Equal( null, job.Prepare(), "a lifted cap reads the big cycle" );
		world.Track( job.Roots );
		check.Equal( 25, job.Roots.Count, "every root is read" );
		job.RunToEnd();
		check.True( job.IsDone && !job.IsCancelled, "and it pastes" );

		var pasted = new HashSet<GameObject>( job.Roots );
		var links = job.Roots.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
		check.True( links.All( x => x.Body.IsValid() && pasted.Contains( x.Body.Root ) ), "every link points at the pasted roots" );
	}
}
