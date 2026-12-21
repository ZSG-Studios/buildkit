/// <summary>Checks first-turn pressure guards and fair progress with simulated owners.</summary>
public static class BlueprintPasteFairnessTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		CheckPressure( check );
		var rig = new BlueprintPasteFqFixture();
		if ( !rig.Start() ) return "requires an idle local Blueprint driver and removal queue";
		try
		{
			CheckPhases( check, rig );
			CheckPrediction( check, rig );
			CheckFairness( check, rig );
		}
		finally { rig.Clean( check ); }
		return check.Result();
	}

	static void CheckPressure( BlueprintCheck check )
	{
		check.True( BlueprintPasteBudget.Pressured( true, 0, 0, 0, 0 ), "explicit catch-up wins even without a fixed sample" );
		check.True( !BlueprintPasteBudget.Pressured( false, 0, 200, 200, 200 ), "no fixed interval means no pressure history" );
		check.True( !BlueprintPasteBudget.Pressured( false, 20, double.NaN, double.NaN, 0 ), "missing samples do not delay a healthy first turn" );
		check.True( !BlueprintPasteBudget.Pressured( false, 20, 29.99, 15.99, 15.99 ), "all inputs below their limits allow work" );
		check.True( BlueprintPasteBudget.Pressured( false, 20, 30, 0, 0 ), "gap pressure starts at one and a half intervals" );
		check.True( BlueprintPasteBudget.Pressured( false, 20, 20, 2 + 14, 0 ),
			"prior whole-step work reserves four milliseconds even when Blueprint's own share was small" );
		check.True( BlueprintPasteBudget.Pressured( false, 20, 20, 0, 16 ), "current elapsed time reaching the reserve blocks the turn" );
		check.True( BlueprintPasteBudget.Pressured( false, 20, 20, 0, 15, 1 ),
			"first-turn prediction at the reserve boundary blocks the turn" );
		check.True( !BlueprintPasteBudget.Pressured( false, 20, 20, 0, 15, 0.5 ),
			"work predicted to finish before the reserve uses the live window" );
		check.True( BlueprintPasteBudget.Pressured( false, 10, 10, 0, 7, 1 ) &&
			!BlueprintPasteBudget.Pressured( false, 25, 25, 0, 7, 1 ), "headroom scales with the actual fixed interval" );
		check.True( BlueprintPasteBudget.Pressured( false, 10, 16, 0, 0 ) &&
			!BlueprintPasteBudget.Pressured( false, 25, 16, 0, 0 ), "pressure changes with the engine interval" );
	}

	static void CheckPhases( BlueprintCheck check, BlueprintPasteFqFixture rig )
	{
		var data = rig.Data( 2, 0, true );
		check.True( data is not null && data.Count == 2, "two-root welded fixture serializes" );
		if ( data is null || data.Count != 2 ) return;
		var job = rig.Job( data, rig.Owner() );
		rig.Driver.Enqueue( job );

		rig.Step( false, 25, 38, 0 );
		check.True( !job.IsPrepared && Unread( job, 0 ) &&
			rig.Driver.PreparedThisTick == 0 && rig.Driver.TurnsThisStep == 0, "gap pressure blocks the first read entirely" );
		rig.Step( false, 25, 25, 2 + 18 );
		check.True( Unread( job, 0 ) && rig.Driver.TurnsThisStep == 0, "prior whole-step work also blocks the first read" );
		rig.Step( false, 25, 25, 0, 20 );
		check.True( Unread( job, 0 ) && rig.Driver.TurnsThisStep == 0, "current step cost blocks the first turn at the reserve boundary" );

		check.Equal( null, job.Prepare(), "prepare the fixture separately to isolate the first spawn boundary" );
		check.True( job.IsPrepared && job.Roots.Count == 2 && job.Roots.All( root => !root.Enabled ),
			"prepared roots start disabled" );
		if ( !job.IsPrepared ) return;
		rig.Step( false, 25, 38, 0 );
		check.True( job.Spawned == 0 && job.Roots.All( root => !root.Enabled ) &&
			rig.Driver.SpawnedThisStep == 0 && rig.Driver.TurnsThisStep == 0, "overload blocks the first spawn entirely" );

		// Put both roots in a real driver job without switching constraints on.
		var item = new BlueprintPasteBudget { Roots = 2, Objects = 32, AtLeastOne = true, OneItem = true };
		job.Step( item );
		check.True( job.AllIn && !job.IsReleasing && !job.IsDone, "both roots spawn before the release turn" );
		var joints = job.Roots.SelectMany( root => root.GetComponentsInChildren<FixedJoint>( true, true ) ).ToList();
		check.True( joints.Count == 1 && joints.All( joint => !joint.GameObject.Enabled ),
			"the copied weld really is disabled before release" );
		rig.Step( true, 25, 25, 0 );
		check.True( job.AllIn && !job.IsReleasing && !job.IsDone && rig.Driver.TurnsThisStep == 0 &&
			joints.All( joint => !joint.GameObject.Enabled ), "catch-up does not begin release" );
		rig.Step( false, 25, 25, 20 );
		check.True( job.AllIn && !job.IsReleasing && !job.IsDone && rig.Driver.TurnsThisStep == 0 &&
			joints.All( joint => !joint.GameObject.Enabled ), "overload blocks constraint release before its first turn" );
		rig.Step();
		check.True( rig.Driver.TurnsThisStep > 0 && (job.IsReleasing || job.IsDone) &&
			joints.All( joint => joint.GameObject.Enabled ), "next healthy step releases the weld immediately" );
		for ( var i = 0; i < 8 && !job.IsDone; i++ ) rig.Step();
		check.True( job.IsDone && !job.IsCancelled && !rig.Driver.Holds( job ), "healthy release finishes without leaving a job slot" );
	}

	static void CheckPrediction( BlueprintCheck check, BlueprintPasteFqFixture rig )
	{
		var data = rig.Data( 1, 0, false );
		check.True( data is not null && data.Count == 1, "one loose root for a timed preparation sample" );
		if ( data is null || data.Count != 1 ) return;
		var trainer = rig.Job( data, rig.Owner(), true );
		trainer.OnPrepared = ( BlueprintPasteJob _ ) =>
		{
			rig.Now += 1.0;
			return null;
		};
		rig.Driver.Enqueue( trainer );
		rig.Step();
		check.True( trainer.IsPrepared && rig.Driver.Paste.LargestItemMs >= 1.0,
			"ordinary driver records a real prepare turn with one millisecond of driven time" );
		if ( !trainer.IsPrepared ) return;

		var predicted = rig.Job( data, rig.Owner(), true );
		var cachedProgress = predicted.ReadProgress;
		check.True( cachedProgress > 0 && Unread( predicted, cachedProgress ), "warm cluster bookkeeping exists before any object read" );
		rig.Driver.Enqueue( predicted );
		rig.Step( false, 20, 20, 0, 15.5 );
		check.True( Unread( predicted, cachedProgress ) && !predicted.IsPrepared,
			"fresh prepare prediction skips the first turn even before elapsed time alone reaches reserve" );
		rig.Step( false, 20, 20, 0, 15.5 );
		check.True( Unread( predicted, cachedProgress ) && !predicted.IsPrepared,
			"an expired estimate cannot start work with half a millisecond remaining" );
		rig.Step( false, 20, 20, 0, 0 );
		check.True( predicted.ReadObjects > 0 && predicted.ReadProgress > cachedProgress, "healthy step immediately resumes the deferred read" );
		for ( var i = 0; i < 8 && (!trainer.IsDone || !predicted.IsDone); i++ ) rig.Step();
		check.True( trainer.IsDone && predicted.IsDone && !trainer.IsCancelled && !predicted.IsCancelled,
			"both prediction fixtures finish without quota changes" );
	}

	static void CheckFairness( BlueprintCheck check, BlueprintPasteFqFixture rig )
	{
		var data = rig.Data( 12, 7, false );
		check.True( data is not null && data.Count == 12 && data.TotalObjects == 96,
			"equal eight-object roots exercise the server object limit" );
		if ( data is null || data.Count != 12 || data.TotalObjects != 96 ) return;
		var jobs = new List<BlueprintPasteJob>();
		for ( var i = 0; i < 3; i++ )
		{
			var job = rig.Job( data, rig.Owner(), true );
			check.Equal( null, job.Prepare(), "owner " + i + " prepares the equal-size fixture" );
			if ( !job.IsPrepared ) return;
			rig.Driver.Enqueue( job );
			jobs.Add( job );
		}

		var allRecent = true;
		var within = true;
		for ( var i = 0; i < 6; i++ )
		{
			var before = jobs.Sum( job => job.Spawned );
			var moved = rig.Step();
			var delta = jobs.Sum( job => job.Spawned ) - before;
			within &= moved == delta * 8 && moved <= 32 && rig.Driver.PreparedThisTick == 0 &&
				rig.Driver.Paste.Within( 0 );
			if ( i == 2 ) allRecent = jobs.All( job => job.Spawned > 0 );
		}
		check.True( within, "all six ordinary steps respect actual object accounting and the 32-object cap" );
		check.True( allRecent, "all three continuously runnable owners got a first turn within three ordinary steps" );
		check.True( jobs.Max( job => job.Spawned ) - jobs.Min( job => job.Spawned ) <= 4,
			"equal-cost owners differ by at most one four-root turn under demand" );

		for ( var i = 0; i < 24 && jobs.Any( job => !job.IsDone ); i++ ) rig.Step();
		check.True( jobs.All( job => job.IsDone && !job.IsCancelled ), "all competing healthy pastes complete" );

		var fresh = rig.Job( data, rig.Owner() );
		rig.Driver.Enqueue( fresh );
		rig.Step( false, 20, 30, 0 );
		check.True( Unread( fresh, 0 ) && fresh.Spawned == 0, "pressure leaves a fresh queued job unread" );
		rig.Step();
		check.True( fresh.ReadProgress > 0 && rig.Driver.PreparedThisTick <= 8,
			"healthy recovery advances the cold read immediately within the eight-object prepare allowance" );
		// The 96-object walk and 96 reads share the eight-object allowance.
		var withinPrepareCap = true;
		for ( var i = 0; i < 31 && !fresh.IsPrepared; i++ )
		{
			rig.Step();
			withinPrepareCap &= rig.Driver.PreparedThisTick <= 8;
		}
		check.True( withinPrepareCap, "every cold prepare step respects the eight-object allowance" );
		if ( !fresh.IsPrepared ) { check.True( false, "fresh paste must prepare" ); return; }
		check.Equal( 96, fresh.ReadObjects, "cold job proceeds from the cluster walk to actual object reads" );
		check.True( fresh.Spawned < fresh.Total, "fresh paste has work left for the spare-capacity control" );
		var remaining = fresh.Total - fresh.Spawned;
		var work = rig.Step();
		check.Equal( Math.Min( 4, remaining ) * 8, work, "a lone ready owner uses its safely available capacity immediately" );
	}
	static bool Unread( BlueprintPasteJob job, int before ) =>
		job.ReadProgress == before && job.ReadObjects == 0 && job.Roots.Count == 0;

}

/// <summary>Temporary paste fixtures only. Policy, the existing driver, and other owners stay intact.</summary>
public sealed class BlueprintPasteFqFixture
{
	readonly List<GameObject> sources = new();
	readonly List<Guid> owners = new();
	readonly List<BlueprintPasteJob> jobs = new();
	System.Func<double> priorClock;
	Scene scene;
	Vector3 origin;
	public BlueprintPasteDriver Driver { get; private set; }
	public double Now { get; set; } = 1000;

	public bool Start()
	{
		scene = Game.ActiveScene;
		var existing = BlueprintPasteDriver.Find( scene );
		if ( !scene.IsValid() || !Networking.IsHost || Connection.Local is null ||
			(existing is not null && (existing.QueuedCount != 0 || existing.RunningCount != 0)) ||
			BlueprintRemoval.Queue().PendingCount != 0 ) return false;
		Driver = BlueprintPasteDriver.For( scene );
		if ( Driver is null ) return false;
		var player = Player.FindLocalPlayer();
		origin = (player.IsValid() ? player.WorldPosition : Vector3.Zero) + Vector3.Up * 1000;
		priorClock = BlueprintClock.State().Override;
		BlueprintClock.State().Override = () => Now;
		return true;
	}

	public Guid Owner()
	{
		var owner = Guid.NewGuid();
		BlueprintOwners.State().Simulated.Add( owner );
		owners.Add( owner );
		return owner;
	}

	public BlueprintData Data( int count, int children, bool weld )
	{
		var roots = new List<GameObject>();
		for ( var i = 0; i < count; i++ )
		{
			var root = scene.CreateObject( true );
			root.Name = "blueprint_fq_source";
			root.WorldPosition = origin + Vector3.Right * (i * 64);
			root.AddComponent<ModelRenderer>().Model = Model.Cube;
			root.AddComponent<BoxCollider>().Scale = new Vector3( 16, 16, 16 );
			root.AddComponent<Rigidbody>().MotionEnabled = false;
			sources.Add( root );
			roots.Add( root );
			for ( var j = 0; j < children; j++ )
			{
				var child = new GameObject( root, true, "blueprint_fq_child" );
				child.LocalPosition = Vector3.Up * j;
			}
		}
		if ( weld )
		{
			var anchor = new GameObject( roots[0], true, "weld" );
			var mount = new GameObject( roots[1], true, "weld" );
			anchor.Tags.Add( "constraint" );
			mount.Tags.Add( "constraint" );
			mount.AddComponent<FixedJoint>().Body = anchor;
		}
		var pose = new Transform( origin );
		return BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( roots, pose ), pose ) );
	}

	public BlueprintPasteJob Job( BlueprintData data, Guid owner, bool warmGroups = false )
	{
		var at = new Transform( origin + Vector3.Forward * ((jobs.Count + 1) * 128f) );
		var job = new BlueprintPasteJob( scene, null, data, at, true, true )
		{
			OwnerId = owner, Clusters = warmGroups ? BlueprintClusters.Find( data.Objects ) : new BlueprintClusters(),
			ExpiresAtMs = Now + BlueprintPolicy.MaxPasteSeconds * 1000.0
		};
		Track( job );
		return job;
	}

	public void Track( BlueprintPasteJob job )
	{
		if ( job is not null ) jobs.Add( job );
	}

	public int Step( bool catchUp = false, double interval = 20, double gap = 20, double previous = 0, double elapsed = 0 )
	{
		Driver.NewTick();
		return Driver.StepPastes( catchUp, interval, gap, previous, Now - elapsed );
	}

	public void Clean( BlueprintCheck check )
	{
		try
		{
			foreach ( var job in jobs )
			{
				BlueprintRemoval.Take( job.Roots, job.OwnerId, null, 0 );
				if ( !job.IsDone ) job.Cancel();
			}
			Step( true );
			for ( var i = 0; i < 100 && BlueprintRemoval.Queue().PendingCount > 0; i++ )
				Driver.StepRemoval( false );
			check.True( jobs.All( job => !Driver.Holds( job ) && job.Roots.All( root => !root.IsValid() || root.IsDestroyed ) ),
				"all fixture jobs and roots retire" );
			check.Equal( 0, BlueprintRemoval.Queue().PendingCount, "fixture removals fully drain" );
		}
		finally
		{
			foreach ( var owner in owners ) BlueprintOwners.State().Simulated.Remove( owner );
			foreach ( var source in sources )
				if ( source.IsValid() ) source.Destroy();
			BlueprintClock.State().Override = priorClock;
		}
	}
}
