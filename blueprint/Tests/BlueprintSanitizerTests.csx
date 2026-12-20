using System.Text.Json.Nodes;

/// <summary>
/// Paste preparation gives every object a new id, keeps references between the pasted objects, and
/// clears references to anything else in the scene.
/// </summary>
public static class BlueprintSanitizerTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 6 );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			var outsider = world.Prop( new Vector3( 0f, 200f, 0f ) );
			var inside = a.AddComponent<BlueprintTestGadget>();
			inside.Target = b;
			var outside = b.AddComponent<BlueprintTestGadget>();
			outside.Target = outsider;
			var outsiderBody = outsider.GetComponent<Rigidbody>();
			outside.Source = outsiderBody;

			var origin = new Transform( a.WorldPosition );
			var objects = DuplicationData.CreateFromObjects( new[] { a, b }, origin ).Objects;
			var text = objects.ToJsonString();
			check.True( text.Contains( a.Id.ToString() ), "the copy holds a's id" );
			check.True( text.Contains( outsider.Id.ToString() ), "the copy references the outsider" );

			BlueprintSanitizer.Prepare( objects, Game.ActiveScene );
			var prepared = objects.ToJsonString();
			check.True( !prepared.Contains( a.Id.ToString() ), "a gets a new id" );
			check.True( !prepared.Contains( b.Id.ToString() ), "b gets a new id" );
			check.True( !prepared.Contains( outsider.Id.ToString() ), "the reference to the outsider is cleared" );
			check.True( !prepared.Contains( outsiderBody.Id.ToString() ), "so is the reference to the outsider's component" );

			// Scene references are checked against a snapshot of the scene's ids, walked only when a paste
			// refers outside itself, and at most once per tick for every paste read in it.
			var snapshot = new BlueprintSceneIds( Game.ActiveScene );
			check.Equal( 0, snapshot.Walks, "a snapshot walks nothing until asked" );
			check.True( snapshot.Contains( outsider.Id.ToString() ), "a live object is in it" );
			check.True( snapshot.Contains( outsiderBody.Id.ToString() ), "and a live component" );
			check.True( !snapshot.Contains( Guid.NewGuid().ToString() ), "an unknown id is not" );
			check.Equal( 1, snapshot.Walks, "asking again walks no more" );

			// Multiple writes on either side of a nested object, including exclusions.
			var local = a.Id.ToString();
			var remote = outsider.Id.ToString();
			var fresh = Guid.NewGuid();
			var sample = new JsonObject
			{
				["__guid"] = local,
				["Asset"] = new JsonObject { ["Path"] = "model", ["Id"] = local, ["Target"] = local },
				["Outside"] = remote,
				["IdValue"] = remote,
				["Again"] = local
			};
			BlueprintSanitizer.Rewrite( sample, new Dictionary<string, Guid> { [local] = fresh }, snapshot );
			check.Equal( fresh, sample["__guid"].GetValue<Guid>(), "first replacement is a typed id" );
			check.Equal( fresh, sample["Asset"]["Target"].GetValue<Guid>(), "nested reference follows the paste" );
			check.Equal( local, sample["Asset"]["Id"].GetValue<string>(), "resource id is preserved" );
			check.Equal( Guid.Empty, sample["Outside"].GetValue<Guid>(), "outside sibling clears" );
			check.Equal( remote, sample["IdValue"].GetValue<string>(), "prefab id is preserved" );
			check.Equal( fresh, sample["Again"].GetValue<Guid>(), "last sibling follows the paste" );
			var driver = BlueprintPasteDriver.For( Game.ActiveScene );
			driver.NewTick();
			var shared = driver.SceneIds;
			check.True( shared == driver.SceneIds, "the runner shares one snapshot through a tick" );
			var own = DuplicationData.CreateFromObjects( new[] { outsider }, origin ).Objects;
			BlueprintSanitizer.Rewrite( own, BlueprintSanitizer.FreshIds( BlueprintSanitizer.CollectIds( own ) ), shared );
			check.Equal( 0, shared.Walks, "a paste referring only to itself and resources (a model's id) walks nothing" );
			for ( var i = 0; i < 3; i++ )
			{
				var both = DuplicationData.CreateFromObjects( new[] { b }, origin ).Objects;
				BlueprintSanitizer.Rewrite( both, BlueprintSanitizer.FreshIds( BlueprintSanitizer.CollectIds( both ) ), shared );
				check.True( !both.ToJsonString().Contains( outsider.Id.ToString() ), "a paste referring outside is cleared, " + i );
			}

			check.Equal( 1, shared.Walks, "three such pastes in a tick walk the scene once" );

			// The snapshot outlives the tick: pastes in the next ticks referring to live objects walk nothing more.
			driver.NewTick();
			check.True( shared == driver.SceneIds, "the next tick keeps the snapshot" );
			var next = DuplicationData.CreateFromObjects( new[] { b }, origin ).Objects;
			BlueprintSanitizer.Rewrite( next, BlueprintSanitizer.FreshIds( BlueprintSanitizer.CollectIds( next ) ), driver.SceneIds );
			check.True( !next.ToJsonString().Contains( outsider.Id.ToString() ), "its reference to a live object is still cleared" );
			check.Equal( 1, shared.Walks, "pastes in consecutive ticks walk the scene once" );

			// An id an older snapshot doesn't know may be an object made since: it walks again, once per tick.
			var made = new GameObject( true, "blueprint_test_sanitizer_late" );
			check.True( shared.Contains( made.Id.ToString() ), "an object made after the snapshot is still found" );
			check.Equal( 2, shared.Walks, "by one more walk" );
			var unknown = Guid.NewGuid().ToString();
			check.True( !shared.Contains( unknown ), "an unknown id in the same tick" );
			check.Equal( 2, shared.Walks, "walks no more" );
			driver.NewTick();
			check.True( !driver.SceneIds.Contains( unknown ), "in a later tick an id found absent before" );
			check.Equal( 2, shared.Walks, "walks nothing: ids that are never objects (an owner's connection) cost one walk in all" );
			made.DestroyImmediate();
			var ids = BlueprintSanitizer.CollectIds( DuplicationData.CreateFromObjects( new[] { a, b }, origin ).Objects );
			check.True( ids.Contains( a.Id.ToString() ) && ids.Contains( b.Id.ToString() ) && ids.Contains( inside.Id.ToString() ), "collecting ids finds objects and components" );
			check.Equal( ids.Count, ids.Distinct().Count(), "each id once" );
			check.True( !ids.Contains( outsider.Id.ToString() ), "a reference is not an id of the blueprint" );

			// a's gadget still points at the new b
			var newB = objects[1] as JsonObject;
			var newBId = newB?["__guid"]?.ToString();
			check.True( !string.IsNullOrEmpty( newBId ) && newBId != b.Id.ToString(), "b's entry has a fresh id" );
			check.True( newBId is not null && prepared.Split( newBId ).Length - 1 >= 2, "a still refers to the new b" );

			// Component ids are remapped too: a reference to b's body follows b's new body id.
			var bodyRef = a.AddComponent<BlueprintTestGadget>();
			var body = b.GetComponent<Rigidbody>();
			bodyRef.Source = body;
			var withBody = DuplicationData.CreateFromObjects( new[] { a, b }, origin ).Objects;
			check.True( withBody.ToJsonString().Contains( body.Id.ToString() ), "the copy references b's body" );
			BlueprintSanitizer.Prepare( withBody, Game.ActiveScene );
			var remapped = withBody.ToJsonString();
			check.True( !remapped.Contains( body.Id.ToString() ), "b's body gets a new id" );
			var newBodyId = FindComponentId( withBody[1] as JsonObject, "Rigidbody" );
			check.True( newBodyId is not null && newBodyId != body.Id.ToString(), "b's body entry has a fresh id" );
			check.True( newBodyId is not null && remapped.Split( newBodyId ).Length - 1 >= 2, "the component reference follows the new body id" );

			// Ids that are neither in the blueprint nor in the scene (and non-id strings) are left alone.
			var stranger = Guid.NewGuid().ToString();
			var loose = new JsonArray( new JsonObject { ["Ref"] = stranger, ["Text"] = "not an id", ["Empty"] = Guid.Empty.ToString() } );
			BlueprintSanitizer.Prepare( loose, Game.ActiveScene );
			check.Equal( stranger, loose[0]?["Ref"]?.ToString(), "an unknown id is kept" );
			check.Equal( "not an id", loose[0]?["Text"]?.ToString(), "a plain string is kept" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}

	// The id of the first component on an object entry whose type name ends with typeName, or null.
	static string FindComponentId( JsonObject obj, string typeName )
	{
		if ( obj?["Components"] is not JsonArray components ) return null;

		foreach ( var component in components )
		{
			var type = component?["__type"]?.ToString();
			if ( type is not null && type.EndsWith( typeName ) ) return component["__guid"]?.ToString();
		}

		return null;
	}
}
