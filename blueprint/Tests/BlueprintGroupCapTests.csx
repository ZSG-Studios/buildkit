/// <summary>
/// Connected builds and the one cap left. A cycle of any size is read in slices, the references around
/// it put back once every root is in, so rings of 25, 100 and 400 linked roots paste whole with every
/// link on the pasted roots. One root is read in one piece: one with 100 children pastes, one past
/// MaxGroupObjects is refused with group_too_big before anything is read, found during the walk
/// without walking its whole tree.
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
			Ring( check, world, policy, scene, 25, 0f );
			Ring( check, world, policy, scene, 100, 600f );
			Ring( check, world, policy, scene, 400, 1200f );
			Children( check, world, scene );
			Wired( check, world, scene );
			SingleRoot( check, world, policy );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}

	// Linked roots in one cycle, pasted whole.
	static void Ring( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy, Scene scene, int count, float y )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < count; i++ ) roots.Add( world.Prop( new Vector3( i * 60f, y, 0f ), "cap_ring_prop" ) );
		for ( var i = 0; i < roots.Count; i++ ) world.Link( roots[i], roots[(i + 1) % roots.Count] );

		var origin = new Transform( roots[0].WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, origin ), origin ) );
		check.True( data is not null && data.Count == count, $"the ring of {count} copies" );
		if ( data is null ) return;

		var clusters = BlueprintClusters.Find( data.Objects );
		check.Equal( 1, clusters.Groups.Count, $"the ring of {count} is one component" );

		var job = new BlueprintPasteJob( scene, world.Caller, data, new Transform( world.Base + new Vector3( 0f, y, 400f ) ), true, true );
		check.Equal( null, job.Prepare(), $"the ring of {count} is read" );
		world.Track( job.Roots );
		check.Equal( count, job.Roots.Count, "every root is read" );
		job.RunToEnd();
		check.True( job.IsDone && !job.IsCancelled, "and pastes" );

		var pasted = new HashSet<GameObject>( job.Roots );
		var links = job.Roots.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
		check.True( links.Count == count * 2 && links.All( x => x.Body.IsValid() && pasted.Contains( x.Body.Root ) ),
			$"all {count * 2} link ends of the ring of {count} point at the pasted roots" );
	}

	// Parts wired in a loop, the way Circuit holds wires: references inside a list on a component.
	static void Wired( BlueprintCheck check, BlueprintTestWorld world, Scene scene )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < 60; i++ ) roots.Add( world.Prop( new Vector3( i * 60f, 2400f, 0f ), "cap_wired_prop" ) );
		var parts = roots.Select( x => x.AddComponent<BlueprintTestGadget>() ).ToList();
		for ( var i = 0; i < parts.Count; i++ )
		{
			var source = parts[(i + 1) % parts.Count];
			parts[i].Label = "part " + i;
			parts[i].Source = source;
			parts[i].Wires = new List<BlueprintTestWire> { new BlueprintTestWire { Input = "in", Source = source, Link = source.GameObject } };
		}

		var origin = new Transform( roots[0].WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, origin ), origin ) );
		if ( data is null ) { check.True( false, "the wired loop copies" ); return; }

		var job = new BlueprintPasteJob( scene, world.Caller, data, new Transform( world.Base + new Vector3( 0f, 2400f, 400f ) ), true, true );
		check.Equal( null, job.Prepare(), "60 parts wired in a loop are read" );
		world.Track( job.Roots );
		job.RunToEnd();
		check.True( job.IsDone && !job.IsCancelled && job.Roots.Count == 60, "and paste" );

		var pasted = job.Roots.Select( x => x.GetComponent<BlueprintTestGadget>( true ) ).Where( x => x.IsValid() ).ToList();
		var held = new HashSet<GameObject>( job.Roots );
		check.Equal( 60, pasted.Count, "every part is there" );
		check.True( pasted.All( x => x.Source.IsValid() && held.Contains( x.Source.GameObject ) && x.Label.StartsWith( "part " ) ), "every part keeps its own values and its source" );
		check.True( pasted.All( x => x.Wires is { Count: 1 } && x.Wires[0].Source == x.Source && held.Contains( x.Wires[0].Link ) ), "every wire is back, on the pasted parts" );
	}

	static void Children( BlueprintCheck check, BlueprintTestWorld world, Scene scene )
	{
		var big = world.Prop( new Vector3( 0f, 1800f, 0f ), "cap_children_prop" );
		for ( var i = 0; i < 100; i++ ) new GameObject( big, false, "cap_children_child" );

		var origin = new Transform( big.WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { big }, origin ), origin ) );
		check.True( data is not null && data.TotalObjects == 101, "the root and its 100 children" );
		if ( data is null ) return;

		var job = new BlueprintPasteJob( scene, world.Caller, data, new Transform( world.Base + new Vector3( 0f, 1800f, 400f ) ), true, true );
		check.Equal( null, job.Prepare(), "one root with 100 children is read" );
		world.Track( job.Roots );
		job.RunToEnd();
		check.True( job.IsDone && !job.IsCancelled && job.Roots.Count == 1 && job.Roots[0].Children.Count >= 100, "and pastes with them" );
	}

	// One root with 40 children is found past the cap during the walk, without walking them all.
	static void SingleRoot( BlueprintCheck check, BlueprintTestWorld world, BlueprintPolicy policy )
	{
		policy.MaxGroupObjects = 24;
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
}
