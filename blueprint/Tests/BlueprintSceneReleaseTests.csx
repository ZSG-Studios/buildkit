/// <summary>
/// Two runners overlap in the same scene during replacement. Completed jobs have
/// already left their queues when the old runner's destruction callback fires.
/// </summary>
public static class BlueprintSceneReleaseTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var scene = Game.ActiveScene;
		var before = BlueprintCallers.Count();
		var firstId = Guid.NewGuid();
		var secondId = Guid.NewGuid();
		var first = new BlueprintCaller();
		var second = new BlueprintCaller();
		var made = new List<GameObject>();
		var jobs = new List<BlueprintPasteJob>();
		try
		{
			BlueprintCallers.Adopt( firstId, first );
			BlueprintCallers.Adopt( secondId, second );
			var oldDriver = Runner( scene, made );
			var replacement = Runner( scene, made );
			var source = scene.CreateObject( true );
			made.Add( source );
			source.Name = "blueprint_release_source";
			source.WorldPosition = new Vector3( 0f, 0f, 8000f );
			source.AddComponent<ModelRenderer>().Model = Model.Cube;
			var origin = new Transform( source.WorldPosition );
			var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { source }, origin ), origin ) );
			check.True( data is not null && data.Count == 1, "the release fixture has one root" );
			if ( data is null ) return check.Result();

			Complete( scene, oldDriver, first, firstId, data, jobs );
			Complete( scene, oldDriver, second, secondId, data, jobs );
			Complete( scene, replacement, second, secondId, data, jobs );
			var newer = second.Job;
			check.True( jobs.All( job => job.IsDone && !job.IsCancelled && job.Spawned == 1 ), "all three pastes succeeded" );
			check.True( first.Job == jobs[0] && newer == jobs[2], "both callers retain their latest completed paste" );
			check.True( jobs.All( job => !oldDriver.Holds( job ) && !replacement.Holds( job ) ), "no runner queue holds a completed job" );

			var copy = new BlueprintCopyJob( scene, first, null, new List<GameObject> { source }, origin, null );
			first.CopyJob = copy;
			oldDriver.EnqueueCopy( copy );
			oldDriver.GameObject.DestroyImmediate();
			check.True( first.Job is null, "destroying the old runner releases its completed paste" );
			check.True( copy.IsDone && first.CopyJob is null, "the old runner releases its queued copy" );
			check.True( second.Job == newer, "the obsolete runner leaves the replacement's completed paste alone" );
			check.Equal( before + 2, BlueprintCallers.Count(), "runner destruction preserves both sessions" );

			replacement.GameObject.DestroyImmediate();
			check.True( second.Job is null, "the replacement releases its own completed paste on destruction" );
			check.True( jobs.All( job => job.Roots.Count == 1 && job.Roots[0].IsValid() && !job.Roots[0].IsDestroyed ),
				"releasing completed jobs leaves their pasted roots intact" );

			// A lost runner leaves an unfinished paste outside every queue.
			var orphan = new BlueprintPasteJob( scene, null, data, origin, true, true ) { OwnerId = firstId };
			first.Job = orphan;
			check.True( orphan.IsOrphaned && !orphan.IsDone, "the unfinished job has no runner" );
			check.True( !first.IsPasting, "checking progress frees the orphan's caller" );
			check.True( orphan.IsDone && orphan.IsCancelled, "the orphan was cancelled before release" );
			check.True( first.Job is null && !first.IsPasting, "the session no longer holds the orphan" );
			first.Job = jobs[0];
			check.True( !first.IsPasting && first.Job == jobs[0], "a completed job remains available to the caller" );
		}
		finally
		{
			BlueprintCallers.Release( firstId );
			BlueprintCallers.Release( secondId );
			foreach ( var job in jobs )
			{
				foreach ( var root in job.Roots )
					if ( root.IsValid() && !root.IsDestroyed ) root.Destroy();
			}
			foreach ( var go in made )
				if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
		}

		check.Equal( before, BlueprintCallers.Count(), "the fixture restores the caller count" );
		return check.Result();
	}

	static BlueprintPasteDriver Runner( Scene scene, List<GameObject> made )
	{
		var go = scene.CreateObject( true );
		made.Add( go );
		go.Name = "blueprint_release_runner";
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<BlueprintPasteDriver>();
	}

	static void Complete( Scene scene, BlueprintPasteDriver driver, BlueprintCaller caller,
		Guid id, BlueprintData data, List<BlueprintPasteJob> jobs )
	{
		var at = new Transform( new Vector3( 100f * (jobs.Count + 1), 0f, 8000f ) );
		var job = new BlueprintPasteJob( scene, null, data, at, true, true ) { OwnerId = id };
		jobs.Add( job );
		caller.Job = job;
		driver.Enqueue( job );
		job.RunToEnd();
		driver.StepPastes( true );
	}
}
