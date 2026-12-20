/// <summary>
/// The paste runner's budgets: running pastes of different owners share ServerPasteObjectsPerTick in turns by owner from a start
/// that moves every tick, each within PasteObjectsPerTick, and the first paste visited always brings in
/// one root even when it is bigger than the budget, so nothing starves and no tick passes the budget by
/// more than one root. Reading is budgeted too: one paste over PrepareObjectsPerTick is read alone in its
/// tick and the next waits for the next tick. A finished paste switches its constraints on together and
/// re-sends each constrained root once, however many joints it holds.
/// </summary>
public static class BlueprintScheduleTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -9 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		try
		{
			// Six loose props: six roots of one object each.
			var props = new List<GameObject>();
			for ( var i = 0; i < 6; i++ ) props.Add( world.Prop( new Vector3( 60f * i, 0f, 0f ) ) );
			var origin = new Transform( props[0].WorldPosition );
			var single = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( props, origin ), origin ) );
			check.True( single is not null && single.Count == 6 && single.TotalObjects == 6, "six one-object roots" );
			if ( single is null ) return check.Result();

			// Three pastes share 5 objects a tick, at most 2 each.
			policy.PastePerTick = 100;
			policy.PasteObjectsPerTick = 2;
			policy.ServerPasteObjectsPerTick = 5;
			var driver = BlueprintPasteDriver.For( scene );
			var jobs = new List<BlueprintPasteJob>();
			for ( var i = 0; i < 3; i++ )
			{
				var job = new BlueprintPasteJob( scene, world.Caller, single, new Transform( world.Base + new Vector3( 0f, 100f * (i + 1), 300f ) ), true, true ) { OwnerId = Owner() };
				check.Equal( null, job.Prepare(), "paste " + i + " reads" );
				world.Track( job.Roots );
				driver.Run( job );
				jobs.Add( job );
			}

			var ticks = 0;
			var overBudget = 0;
			var overShare = 0;
			var unfair = 0;
			while ( jobs.Any( x => !x.IsDone ) && ticks < 50 )
			{
				var before = jobs.Select( x => x.Spawned ).ToList();
				var spent = driver.StepPastes();
				ticks++;

				if ( spent > 5 ) overBudget++;
				for ( var i = 0; i < 3; i++ )
				{
					if ( jobs[i].Spawned - before[i] > 2 ) overShare++;
				}

				// Round-robin: while all three still have roots to bring in, none is more than a turn ahead.
				var counts = jobs.Select( x => x.Spawned ).ToList();
				if ( counts.All( x => x < 6 ) && counts.Max() - counts.Min() > 2 ) unfair++;
			}

			check.True( jobs.All( x => x.IsDone && !x.IsCancelled ), "every paste finishes" );
			check.Equal( 0, overBudget, "no tick brings in more than the server-wide budget" );
			check.Equal( 0, overShare, "no paste brings in more than its own share in a tick" );
			check.Equal( 0, unfair, "the pastes take turns" );
			check.True( ticks >= 4 && ticks <= 6, "18 objects at 5 a tick take four ticks, give or take the finish (" + ticks + ")" );
			check.Equal( 0, driver.RunningCount, "finished pastes leave the runner" );

			// Each owner keeps its slot across capped rounds until its final item.
			var crowd = new List<BlueprintPasteJob>();
			for ( var i = 0; i < 16; i++ )
			{
				var job = new BlueprintPasteJob( scene, world.Caller, single, new Transform( world.Base + new Vector3( 0f, 100f * (i + 1), 700f ) ), true, true ) { OwnerId = Owner() };
				check.Equal( null, job.Prepare(), "crowd paste reads" );
				world.Track( job.Roots );
				driver.Run( job );
				crowd.Add( job );
			}

			driver.StepPastes( true );
			check.True( crowd.All( x => x.Spawned == 0 ) && driver.Owners.Count == 16, "catch-up retains every owner without spawning" );
			for ( var round = 0; round < 128 && crowd.Any( x => !x.IsDone ); round++ )
			{
				var previous = crowd.Select( x => x.Spawned ).ToList();
				check.True( driver.StepPastes() <= 5, "crowd respects server cap" );
				check.True( crowd.Select( (job, i) => job.Spawned - previous[i] ).All( delta => delta <= 2 ), "crowd respects paste cap" );
				check.Equal( crowd.Count( x => !x.IsDone ), driver.Owners.Count, "only unfinished owners remain" );
			}
			check.True( crowd.All( x => x.IsDone && !x.IsCancelled && x.Spawned == 6 ), "all sixteen pastes finish" );

			// A root bigger than every budget still comes in: alone, on the turn its paste is first.
			var a = world.Prop( new Vector3( 0f, 400f, 0f ) );
			var b = world.Prop( new Vector3( 60f, 400f, 0f ) );
			world.Link( a, b );
			var pairOrigin = new Transform( a.WorldPosition );
			var pair = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { a, b }, pairOrigin ), pairOrigin ) );
			check.True( pair is not null && pair.TotalObjects == 4, "two roots of two objects each" );
			if ( pair is null ) return check.Result();

			policy.PasteObjectsPerTick = 1;
			policy.ServerPasteObjectsPerTick = 1;
			var big = new List<BlueprintPasteJob>();
			for ( var i = 0; i < 2; i++ )
			{
				var job = new BlueprintPasteJob( scene, world.Caller, pair, new Transform( world.Base + new Vector3( 0f, 800f + 100f * i, 300f ) ), true, true ) { OwnerId = Owner() };
				check.Equal( null, job.Prepare(), "big paste " + i + " reads" );
				world.Track( job.Roots );
				driver.Run( job );
				big.Add( job );
			}

			check.Equal( 2, big[0].SizeOf( 0 ), "each root costs two objects" );
			check.Equal( 2, driver.StepPastes(), "one tick brings in one root, past the budget by that root only" );
			check.Equal( 1, big.Sum( x => x.Spawned ), "and only one" );
			check.Equal( 2, driver.StepPastes(), "the next tick another paste goes first" );
			check.True( big.All( x => x.Spawned == 1 ), "so each paste got a root" );
			var guard = 0;
			while ( big.Any( x => !x.IsDone ) && guard++ < 20 ) driver.StepPastes();
			check.True( big.All( x => x.IsDone && !x.IsCancelled ), "both finish" );

			// Reading: the first read of a tick always goes ahead, a second that doesn't fit waits.
			policy.Reset();
			policy.PasteCooldown = 0f;
			policy.CopyCooldown = 0f;
			policy.CopiesPerSecondTotal = 0;
			policy.PrepareObjectsPerTick = 3;
			check.Equal( null, world.Copy( a ), "the linked pair copies" );

			// Walked for its groups beforehand (a held blueprint keeps them), so the paste below only reads.
			var held = BlueprintCallers.For( world.Caller ).Clip;
			check.True( held.Clusters.Step( held.Data.Objects, null ), "the blueprint is walked for its groups" );
			driver.NewTick();
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 1200f ) ), "a paste bigger than the read budget" );
			var session = BlueprintCallers.For( world.Caller );
			var readNow = session.Job;
			check.True( readNow is { IsPrepared: false }, "the request reads nothing" );
			driver.StepPastes();
			check.True( readNow is { IsPrepared: true }, "the next step reads it whole as the tick's first read" );
			check.Equal( 4, driver.PreparedThisTick, "taking its four objects from the tick's budget" );

			session.Job = null;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 1500f ) ), "a second paste in the same tick is taken" );
			var waits = session.Job;
			check.True( waits is { IsPrepared: false }, "but waits to be read" );
			check.Equal( 1, BlueprintPasteDriver.Queued( scene ), "in line" );
			driver.StepPastes();
			check.True( waits is { IsPrepared: false }, "a step in the same tick still doesn't read it" );
			driver.NewTick();
			driver.StepPastes();
			check.True( waits is { IsPrepared: true }, "the next tick does" );
			world.Track( waits?.Roots ?? new List<GameObject>() );
			readNow?.RunToEnd();
			waits?.RunToEnd();

			// Releasing: one re-send per constrained root, not per joint.
			var x1 = world.Prop( new Vector3( 0f, -300f, 0f ) );
			var x2 = world.Prop( new Vector3( 60f, -300f, 0f ) );
			var x3 = world.Prop( new Vector3( 120f, -300f, 0f ) );
			world.Weld( x1, x2 );
			world.Weld( x1, x3 );
			world.Weld( x1, x2 );
			var deferredObjects = new List<GameObject>();
			var deferredComponents = new List<Component>();
			BlueprintConstraints.Defer( x1, deferredObjects, deferredComponents );
			check.Equal( 3, deferredObjects.Count, "three welds held back on one root" );
			var targets = new List<GameObject>();
			BlueprintConstraints.Enable( deferredObjects, deferredComponents, targets, ( GameObject go ) => go == go.Root );
			check.Equal( 1, targets.Count, "the root holding them is re-sent once" );
			check.True( targets.Contains( x1 ), "and it is that root" );
		}
		finally
		{
			world.Clean();
			BlueprintOwners.Clear();
		}

		return check.Result();
	}

	// A simulated connected owner, so each paste takes its own turns (BlueprintOwners is emptied afterwards).
	static Guid Owner()
	{
		var id = Guid.NewGuid();
		BlueprintOwners.State().Simulated.Add( id );
		return id;
	}
}
