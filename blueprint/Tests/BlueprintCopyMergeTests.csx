/// <summary>
/// Whether a copy can be serialized a slice of roots at a time: a 100-root contraption, welded in a chain
/// and wired (a ManualLink pair and a Circuit-style component wire every fifth root), is copied in one
/// DuplicationData.CreateFromObjects call and again in slices of 16 merged by BlueprintCopyMerge. Both
/// must hold the same objects in the same order (the same JSON), the same bounds, preview models and
/// packages, and the merged copy must paste whole, every weld, link and wire pointing at pasted roots.
/// </summary>
public static class BlueprintCopyMergeTests
{
	const int Count = 100;
	const int Slice = 16;

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 13 );
		BlueprintPasteJob job = null;
		try
		{
			// The fixture links every fifth root back along the chain, so one component of 20 roots
			// (past MaxGroupObjects) holds it together. The test checks merged slices equal one copy,
			// not the group cap (BlueprintGroupCapTests does), so it lifts the cap for the paste.
			BlueprintPolicy.Current().MaxGroupObjects = 0;

			var roots = new List<GameObject>();
			for ( var i = 0; i < Count; i++ )
			{
				roots.Add( world.Prop( new Vector3( (i % 10) * 60f, (i / 10) * 60f, 0f ), "merge_" + i ) );
			}

			for ( var i = 1; i < Count; i++ ) world.Weld( roots[i], roots[i - 1] );

			for ( var i = 5; i < Count; i += 5 )
			{
				var pair = world.Link( roots[i], roots[i - 5] );
				var source = roots[i - 5].GetComponent<BlueprintTestGadget>() ?? roots[i - 5].AddComponent<BlueprintTestGadget>();
				var target = roots[i].GetComponent<BlueprintTestGadget>() ?? roots[i].AddComponent<BlueprintTestGadget>();
				target.Source = source;
				target.Wires = new List<BlueprintTestWire> { new BlueprintTestWire { Input = "in", Source = source, Link = pair[1] } };
			}

			// For the paste below: frozen bodies, so nothing moves while the copies are compared.
			foreach ( var root in roots ) root.GetComponent<Rigidbody>().MotionEnabled = false;

			var origin = new Transform( roots[0].WorldPosition );
			var single = DuplicationData.CreateFromObjects( roots, origin );

			var merge = new BlueprintCopyMerge();
			for ( var start = 0; start < Count; start += Slice )
			{
				merge.Append( DuplicationData.CreateFromObjects( roots.Skip( start ).Take( Slice ).ToList(), origin ) );
			}

			var merged = merge.Data;
			check.Equal( (Count + Slice - 1) / Slice, merge.Slices, "the copy is made in slices" );
			check.Equal( single.Objects.Count, merged.Objects.Count, "the same number of roots" );

			var same = true;
			for ( var i = 0; i < Math.Min( single.Objects.Count, merged.Objects.Count ); i++ )
			{
				if ( single.Objects[i].ToJsonString() != merged.Objects[i].ToJsonString() ) same = false;
			}

			check.True( same, "every root serializes the same, in the same order" );
			check.Near( single.Bounds.Mins, merged.Bounds.Mins, 0.01f, "the same bounds (mins)" );
			check.Near( single.Bounds.Maxs, merged.Bounds.Maxs, 0.01f, "the same bounds (maxs)" );
			check.Equal( single.PreviewModels.Count, merged.PreviewModels.Count, "the same preview models" );
			check.True( single.Packages.OrderBy( x => x ).SequenceEqual( merged.Packages.OrderBy( x => x ) ), "the same packages" );

			var singleText = BlueprintData.Write( single, origin );
			var mergedText = BlueprintData.Write( merged, origin );
			var data = BlueprintData.Read( mergedText );
			check.True( data is not null, "the merged copy reads as a blueprint" );
			check.Equal( BlueprintData.Read( singleText )?.TotalObjects ?? -1, data?.TotalObjects ?? -2, "the same number of objects in all" );
			if ( data is null ) return check.Result();

			// The merged copy pastes whole, every reference pointing at the pasted roots.
			var placement = new Transform( world.Base + new Vector3( 0f, 0f, 500f ) );
			job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, placement, true, true );
			job.RunToEnd();
			world.Track( job.Roots );
			check.True( job.IsDone && !job.IsCancelled, "the merged copy pastes" );
			check.Equal( Count, job.Roots.Count, "every root is pasted" );

			var pasted = new HashSet<GameObject>( job.Roots );
			var joints = job.Roots.SelectMany( x => x.GetComponentsInChildren<FixedJoint>( true, true ) ).ToList();
			check.Equal( Count - 1, joints.Count, "every weld is pasted" );
			check.True( joints.All( x => x.Body.IsValid() && pasted.Contains( x.Body.Root ) ), "every weld joins pasted roots" );

			var links = job.Roots.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
			check.Equal( 2 * (Count / 5 - 1), links.Count, "every link end is pasted" );
			check.True( links.All( x => x.Body.IsValid() && pasted.Contains( x.Body.Root ) ), "every link points at pasted roots" );

			var wires = job.Roots.Select( x => x.GetComponent<BlueprintTestGadget>( true ) ).Where( x => x.IsValid() && x.Wires is { Count: > 0 } ).ToList();
			check.Equal( Count / 5 - 1, wires.Count, "every wire is pasted" );
			check.True( wires.All( x => x.Source.IsValid() && pasted.Contains( x.Source.GameObject.Root ) ), "every component reference points at pasted roots" );
			check.True( wires.All( x => x.Wires[0].Source.IsValid() && pasted.Contains( x.Wires[0].Source.GameObject.Root ) ), "every wire entry points at pasted roots" );
		}
		finally
		{
			if ( job is not null )
			{
				foreach ( var root in job.Roots )
				{
					if ( root.IsValid() && !root.IsDestroyed ) root.Destroy();
				}
			}

			world.Clean();
		}

		return check.Result();
	}
}
