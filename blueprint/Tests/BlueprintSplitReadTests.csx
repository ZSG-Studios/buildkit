using System.Text.Json.Nodes;

/// <summary>
/// Whether a paste may read roots that refer to each other in separate batches: the engine must resolve
/// a reference to an object read in an EARLIER batch against the scene. Each case reads the referenced
/// root first in its own batch, then the root that refers to it in a second batch, with the ids made
/// fresh the way a paste makes them, and checks the reference points at the pasted object:
/// - a two-root weld (the joint on A, its Body the anchor under B);
/// - a Circuit-style wire (a component on A holding a component reference to B's component, and a
///   list of wire entries holding one);
/// - a three-root ManualLink cycle, read in one batch, comes back whole (a strongly connected group
///   can't be split, so it is always one read).
/// This decides whether Blueprint reads references in strongly connected order in slices (B2), or keeps
/// whole groups capped by MaxGroupObjects.
/// </summary>
public static class BlueprintSplitReadTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -13 );
		var made = new List<GameObject>();
		try
		{
			Weld( check, world, made );
			Wire( check, world, made );
			Cycle( check, world, made );
		}
		finally
		{
			foreach ( var go in made )
			{
				if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
			}

			world.Clean();
		}

		return check.Result();
	}

	static void Weld( BlueprintCheck check, BlueprintTestWorld world, List<GameObject> made )
	{
		var a = world.Prop( Vector3.Zero, "split_weld_a" );
		var b = world.Prop( new Vector3( 80f, 0f, 0f ), "split_weld_b" );
		var weld = world.Weld( a, b );

		var objects = Copy( world, new List<GameObject> { a, b } );
		var reader = new Reader( objects, world.Base + new Vector3( 0f, 0f, 400f ) );

		// The referenced root first, in its own batch; the root holding the joint after it.
		var newB = reader.Batch( made, new[] { 1 } )[0];
		var newA = reader.Batch( made, new[] { 0 } )[0];
		check.True( newA.IsValid() && newB.IsValid(), "weld: both roots read" );
		if ( !newA.IsValid() || !newB.IsValid() ) return;

		var joint = newA.GetComponentsInChildren<FixedJoint>( true, true ).FirstOrDefault();
		check.True( joint.IsValid(), "weld: the joint is read" );
		if ( !joint.IsValid() ) return;

		check.True( joint.Body.IsValid(), "weld: the joint's body resolves across batches" );
		check.True( joint.Body.IsValid() && joint.Body.Root == newB, "weld: the joint's body is the pasted b's anchor" );
		check.True( joint.Body != weld.Body, "weld: the joint doesn't point at the original" );
	}

	static void Wire( BlueprintCheck check, BlueprintTestWorld world, List<GameObject> made )
	{
		var a = world.Prop( new Vector3( 0f, 200f, 0f ), "split_wire_target" );
		var b = world.Prop( new Vector3( 80f, 200f, 0f ), "split_wire_source" );
		var source = b.AddComponent<BlueprintTestGadget>();
		source.Label = "source";
		var target = a.AddComponent<BlueprintTestGadget>();
		target.Source = source;
		target.Target = b;
		target.Wires = new List<BlueprintTestWire> { new BlueprintTestWire { Input = "in", Source = source } };

		var objects = Copy( world, new List<GameObject> { a, b } );
		var reader = new Reader( objects, world.Base + new Vector3( 0f, 200f, 400f ) );

		// The source first; the target, which refers to the source's component, in a second batch.
		var newSourceRoot = reader.Batch( made, new[] { 1 } )[0];
		var newTargetRoot = reader.Batch( made, new[] { 0 } )[0];
		check.True( newSourceRoot.IsValid() && newTargetRoot.IsValid(), "wire: both roots read" );
		if ( !newSourceRoot.IsValid() || !newTargetRoot.IsValid() ) return;

		var newSource = newSourceRoot.GetComponent<BlueprintTestGadget>( true );
		var newTarget = newTargetRoot.GetComponent<BlueprintTestGadget>( true );
		check.True( newSource.IsValid() && newTarget.IsValid(), "wire: both gadgets read" );
		if ( !newSource.IsValid() || !newTarget.IsValid() ) return;

		check.True( newTarget.Target == newSourceRoot, "wire: an object reference resolves across batches" );
		check.True( newTarget.Source.IsValid() && newTarget.Source == newSource, "wire: a component reference resolves across batches" );
		var wire = newTarget.Wires?.FirstOrDefault();
		check.True( wire is not null && wire.Source.IsValid() && wire.Source == newSource, "wire: a wire entry's component reference resolves across batches" );
	}

	static void Cycle( BlueprintCheck check, BlueprintTestWorld world, List<GameObject> made )
	{
		var a = world.Prop( new Vector3( 0f, 400f, 0f ), "split_cycle_a" );
		var b = world.Prop( new Vector3( 80f, 400f, 0f ), "split_cycle_b" );
		var c = world.Prop( new Vector3( 160f, 400f, 0f ), "split_cycle_c" );
		world.Link( a, b );
		world.Link( b, c );
		world.Link( c, a );

		var objects = Copy( world, new List<GameObject> { a, b, c } );
		var clusters = BlueprintClusters.Find( objects );
		check.Equal( 1, clusters.Groups.Count, "cycle: the three linked roots are one group" );

		var reader = new Reader( objects, world.Base + new Vector3( 0f, 400f, 400f ) );
		var roots = reader.Batch( made, new[] { 0, 1, 2 } );
		check.Equal( 3, roots.Count( x => x.IsValid() ), "cycle: three roots read in one batch" );

		var pasted = new HashSet<GameObject>( roots );
		var links = roots.Where( x => x.IsValid() ).SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
		check.Equal( 6, links.Count, "cycle: six link ends" );
		check.True( links.All( x => x.Body.IsValid() && pasted.Contains( x.Body.Root ) ), "cycle: every link points into the pasted roots" );
	}

	static JsonArray Copy( BlueprintTestWorld world, List<GameObject> roots )
	{
		var origin = new Transform( roots[0].WorldPosition );
		var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, origin ), origin ) );
		return data.Objects;
	}

	// Reads blueprint roots the way a paste does (fresh ids for every id the blueprint holds, switched
	// off, scripts disabled), one batch per call.
	sealed class Reader
	{
		readonly JsonArray objects;
		readonly Dictionary<string, Guid> ids;
		readonly BlueprintSceneIds sceneIds;
		readonly Vector3 at;

		public Reader( JsonArray objects, Vector3 at )
		{
			this.objects = objects;
			this.at = at;
			ids = BlueprintSanitizer.FreshIds( BlueprintSanitizer.CollectIds( objects ) );
			sceneIds = new BlueprintSceneIds( Game.ActiveScene );
		}

		public List<GameObject> Batch( List<GameObject> made, int[] indices )
		{
			var read = new List<GameObject>();
			using ( Game.ActiveScene.BatchGroup() )
			{
				foreach ( var index in indices )
				{
					var obj = objects[index].DeepClone().AsObject();
					BlueprintSanitizer.Rewrite( obj, ids, sceneIds );
					obj["Enabled"] = false;

					var position = BlueprintShape.ReadVector( obj["Position"], Vector3.Zero );
					var go = new GameObject( false );
					go.Deserialize( obj, new GameObject.DeserializeOptions { TransformOverride = new Transform( at + position ), DisableScripts = true } );
					made.Add( go );
					read.Add( go );
				}
			}

			return read;
		}
	}
}
