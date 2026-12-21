/// <summary>Run the fixed host admission deadline against waiting and partially spawned jobs.</summary>
public static class BlueprintPasteDeadlineTests
{
	const string Timeout = "blueprint.refuse.paste_timeout";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var rig = new BlueprintPasteFqFixture();
		if ( !rig.Start() ) return "requires an idle local Blueprint driver and removal queue";
		var caller = Connection.Local;
		var before = BlueprintCallers.Count();
		var previous = BlueprintCallers.For( caller );
		var hadSession = BlueprintCallers.Count() == before;
		var session = new BlueprintCaller();
		BlueprintCallers.Adopt( caller.Id, session );
		try
		{
			check.True( BlueprintPolicy.MaxPasteSeconds == 120.0 && BlueprintPolicy.MaxRemovalSeconds == 120.0,
				"paste and normal removal use the fixed 120-second limit or target" );
			Deadline( check, rig, session );
			CheckDepartedOnCatchUp( check, rig );
			Revocation( check, rig, session );
		}
		finally
		{
			try { rig.Clean( check ); }
			finally
			{
				if ( hadSession ) BlueprintCallers.Adopt( caller.Id, previous );
				else BlueprintCallers.Release( caller.Id );
			}
		}
		return check.Result();
	}

	static void Revocation( BlueprintCheck check, BlueprintPasteFqFixture rig, BlueprintCaller session )
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return;
		var policy = BlueprintPolicy.Current();
		var prior = policy.Allow;
		try
		{
			var granted = true;
			policy.Allow = ( Connection caller ) => caller == Connection.Local && !granted
				? "blueprint.refuse.not_allowed" : prior?.Invoke( caller );
			session.Clip = new BlueprintClip( rig.Data( 12, 0, false ) );
			var created = 0;
			var request = new BlueprintPasteRequest
			{
				Caller = Connection.Local, Player = player, Point = player.WorldPosition + Vector3.Up * 1300,
				OnCreated = ( List<GameObject> roots ) => created++
			};
			for ( var pass = 0; pass < 2; pass++ )
			{
				session.LastPaste = RealTime.Now - BlueprintPolicy.Current().PasteCooldown - 1;
				granted = true;
				var result = BlueprintHost.Hooks().Paste( request );
				var job = session.Job;
				check.True( result.Reason is null && job is { IsDone: false }, "guarded admission " + result.Reason );
				if ( result.Reason is not null || job is null ) return;
				rig.Track( job );
				if ( pass == 1 )
				{
					for ( var i = 0; i < 12 && job.Spawned == 0 && !job.IsDone; i++ ) rig.Step();
					check.True( job.Spawned > 0 && job.Spawned < job.Total, "revocation between spawn slices" );
				}
				var before = job.Spawned;
				var made = job.Roots.ToArray();
				granted = false;
				for ( var i = 0; i < 12 && !job.IsDone; i++ ) rig.Step();
				check.True( job.IsCancelled && job.Refusal == "blueprint.refuse.not_allowed" &&
					job.Spawned == before && created == pass && !session.IsPasting, "revocation stops deferred paste" );
				check.True( made.All( root => !root.IsValid() || root.IsDestroyed || !root.Enabled ),
					"revocation makes partial paste inert" );
			}
		}
		finally { policy.Allow = prior; }
	}

	static void Deadline( BlueprintCheck check, BlueprintPasteFqFixture rig, BlueprintCaller session )
	{
		var blueprint = rig.Data( 12, 0, false );
		check.True( blueprint is not null && blueprint.Count == 12 && blueprint.Packages.Count == 0,
			"fixture uses 12 stock roots without asset downloads" );
		if ( blueprint is null || blueprint.Count != 12 || blueprint.Packages.Count != 0 ) return;
		session.Clip = new BlueprintClip( blueprint );

		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "real local player for host admission" );
		if ( !player.IsValid() ) return;
		var hooks = BlueprintHost.Hooks();
		var undoCalls = 0;
		var createdCalls = 0;
		GameObject undo = null;
		var request = new BlueprintPasteRequest
		{
			Caller = Connection.Local, Player = player, Point = player.WorldPosition + Vector3.Up * 1300,
			OnCreated = ( List<GameObject> roots ) => { if ( roots.Count == 12 ) createdCalls++; },
			OnUndo = ( GameObject marker ) => { undoCalls++; undo = marker; return marker.IsValid(); }
		};

		var acceptedAt = rig.Now;
		var result = hooks.Paste( request );
		var partial = session.Job;
		rig.Track( partial );
		check.True( result.Reason is null && result.Count == 0 && result.Total == 12 && partial is not null,
			"host accepts a real deferred paste without reading in the request: " + result.Reason );
		if ( partial is null ) return;
		var expires = acceptedAt + 120000.0;
		check.Equal( expires, partial.ExpiresAtMs, "host stamps the absolute deadline at acceptance" );

		for ( var i = 0; i < 12 && partial.Spawned == 0 && !partial.IsDone; i++ ) rig.Step();
		check.True( partial.IsPrepared && partial.Spawned > 0 && partial.Spawned < partial.Total && !partial.IsDone,
			"the real admission is actively part-spawned before expiry" );
		check.True( undoCalls == 1 && createdCalls == 1 && BlueprintUndoBundle.Find( undo ).IsValid(),
			"normal admission made one undo bundle and one creation callback" );
		if ( !partial.IsPrepared || partial.Spawned <= 0 || partial.Spawned >= partial.Total || partial.IsDone ) return;
		var made = partial.Roots.ToArray();
		check.True( made.Any( root => root.Enabled ) && made.Any( root => !root.Enabled ),
			"timeout must retire both enabled and waiting roots" );
		var spawned = partial.Spawned;

		var unread = rig.Job( blueprint, rig.Owner() );
		rig.Driver.Enqueue( unread );
		rig.Now = expires - 1;
		var bystander = rig.Job( blueprint, rig.Owner(), true );
		var warmProgress = bystander.ReadProgress;
		check.True( warmProgress > 0 && Unread( bystander, warmProgress ), "warm bystander has cached grouping without an object read" );
		rig.Driver.Enqueue( bystander );
		rig.Step( false, 20, 30, 0 );
		check.True( !unread.Expired( rig.Now ) && !partial.Expired( rig.Now ) && !unread.IsDone &&
			!partial.IsDone && partial.Spawned == spawned && Unread( unread, 0 ) && Unread( bystander, warmProgress ) &&
			rig.Driver.Holds( unread ) && rig.Driver.Holds( partial ) && session.IsPasting,
			"at 119,999 ms overload defers the waiting and partial jobs without expiring either" );

		rig.Now = expires;
		check.True( unread.Expired( rig.Now ) && partial.Expired( rig.Now ), "both expire at exactly 120,000 ms" );
		rig.Step( true );
		check.True( unread.IsDone && unread.IsCancelled && unread.Refusal == Timeout && Unread( unread, 0 ) && !rig.Driver.Holds( unread ), "unread job expires on catch-up without reading" );
		check.True( partial.IsDone && partial.IsCancelled && partial.Refusal == Timeout && partial.Spawned == spawned &&
			!rig.Driver.Holds( partial ) && !session.IsPasting && hooks.Progress( Connection.Local ).Done,
			"partial timeout terminates progress and releases the owner and queue slot" );
		check.True( made.All( root => root.IsValid() && !root.IsDestroyed && !root.Enabled && BlueprintRemoval.IsPending( root ) ),
			"timeout makes exact partial roots inert and queues them without synchronous destruction" );
		check.Equal( made.Length, BlueprintRemoval.Queue().PendingCount, "one pending removal per timed-out root" );
		check.Equal( 0, rig.Driver.StepRemoval( true ), "none of the rollback is destroyed in catch-up" );
		check.True( !bystander.IsDone && rig.Driver.Holds( bystander ) && Unread( bystander, warmProgress ),
			"unrelated queued work survives cleanup and stays idle on catch-up" );

		// The paste cooldown uses RealTime.Now, not the driven Blueprint clock. Age it only in this
		// test-owned session, independently of the already verified deadline and cleanup.
		session.LastPaste = RealTime.Now - Math.Max( 120.0, BlueprintPolicy.Current().PasteCooldown ) - 1;
		rig.Now += 1;
		var reopened = hooks.Paste( request );
		var fresh = session.Job;
		rig.Track( fresh );
		check.True( reopened.Reason is null && fresh is not null && fresh != partial &&
			fresh.ExpiresAtMs == rig.Now + 120000.0 && rig.Driver.Holds( fresh ),
			"fresh request is accepted with its own deadline after cleanup: " + reopened.Reason );

		partial.Expire();
		rig.Step( true );
		check.True( session.Job == fresh && partial.Spawned == spawned && partial.Refusal == Timeout &&
			BlueprintRemoval.Queue().PendingCount == made.Length && rig.Driver.TurnsThisStep == 0 &&
			undoCalls == 1 && createdCalls == 1, "repeated expiry cannot resurrect the job, requeue roots or clear a fresh request" );

		for ( var i = 0; i < 24 && (fresh is { IsDone: false } || !bystander.IsDone); i++ )
		{
			rig.Step();
			rig.Driver.StepRemoval( false );
		}
		check.True( fresh is { IsDone: true, IsCancelled: false } && bystander.IsDone && !bystander.IsCancelled,
			"the next healthy steps finish both the unaffected owner and the fresh real paste" );
		check.True( made.All( root => !root.IsValid() || root.IsDestroyed ) && BlueprintRemoval.Queue().PendingCount == 0 &&
			undoCalls == 2 && createdCalls == 2, "rollback leaves no roots and only the two actual admissions invoke creation" );
	}

	static void CheckDepartedOnCatchUp( BlueprintCheck check, BlueprintPasteFqFixture rig )
	{
		var queue = BlueprintRemoval.Queue();
		check.True( queue.PendingCount == 0, "disconnect fixture starts after previous cleanup" );
		if ( queue.PendingCount != 0 ) return;
		if ( RealTime.Now < 1.0 )
		{
			check.True( false, "disconnect tick requires the host prune clock to be at least one second old" );
			return;
		}
		var data = rig.Data( 2, 0, false );
		if ( data is null || data.Count != 2 )
		{
			check.True( false, "disconnect fixture contains two stock roots" );
			return;
		}

		var scene = new Scene();
		var owner = rig.Owner();
		var run = BlueprintPasteDriver.For( scene );
		BlueprintPasteJob job = null;
		try
		{
			job = new BlueprintPasteJob( scene, null, data, new Transform( Vector3.Up * 500f ), true, true )
			{
				OwnerId = owner, ExpiresAtMs = rig.Now + 120000.0
			};
			run.Enqueue( job );
			check.Equal( null, job.Prepare(), "departing owner's roots prepare" );
			job.Step( 1 );
			check.True( job.Spawned == 1 && job.Roots.Count == 2 && !job.IsDone &&
				job.Roots[0].Enabled && !job.Roots[1].Enabled,
				"disconnect happens after one root is enabled and before the second" );
			if ( job.Spawned != 1 || job.Roots.Count != 2 || job.IsDone ) return;

			var roots = job.Roots.ToArray();
			// Warm an ordinary removal window with spare capacity. The fresh driver has not
			// yet run its once-a-second prune. Its catch-up tick must not reuse this window.
			run.StepRemoval( false );
			check.True( run.Removal.Has(), "previous removal window had remaining time" );
			BlueprintCallers.Adopt( owner, new BlueprintCaller { Job = job } );
			check.True( Connection.Find( owner ) is null && BlueprintOwners.Connected( owner ),
				"prune sees a departed session while the synthetic owner prevents a driver-only Drop" );
			run.Tick( true );

			check.True( job.IsDone && job.IsCancelled && !run.Holds( job ),
				"the catch-up tick prunes and retires the departed caller" );
			check.True( roots.All( root => root.IsValid() && !root.IsDestroyed && !root.Enabled && BlueprintRemoval.IsPending( root ) ) &&
				queue.PendingCount == roots.Length, "prune only marks roots inert and pending during catch-up" );
			run.StepRemoval( false );
			check.True( roots.All( root => !root.IsValid() || root.IsDestroyed ) && queue.PendingCount == 0,
				"the next ordinary removal window drains the departed roots" );
		}
		finally
		{
			BlueprintCallers.Release( owner );
			if ( job is not null )
			{
				BlueprintRemoval.Take( job.Roots, owner, null, 0 );
				if ( !job.IsDone ) job.Cancel();
				for ( var i = 0; i < 4 && queue.PendingCount > 0; i++ ) run.StepRemoval( false );
			}
			scene.Destroy();
		}
	}

	static bool Unread( BlueprintPasteJob job, int before ) =>
		job.ReadProgress == before && job.ReadObjects == 0 && job.Roots.Count == 0;
}
