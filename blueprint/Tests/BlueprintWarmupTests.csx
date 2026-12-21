/// <summary>Use real Builder recipes, copies, and the stepped Blueprint paste driver.</summary>
public static class BlueprintWarmupTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 ||
			!Player.FindLocalPlayer().IsValid() )
			return "requires disposable solo host with local player";
		if ( Game.ActiveScene.GetSystem<BuilderBuildQueue>() is null )
			return "native Builder queue unavailable";

		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 0 );
		try
		{
			var go = new GameObject( false, "bk_bi_warmup_block" );
			world.Track( new[] { go } );
			go.Tags.Add( "removable" );
			go.WorldPosition = world.Base;
			var block = go.AddComponent<BuilderProp>();
			block.Shape = BuilderCatalog.Shape.Box;
			block.Size = new Vector3( 8f, 48f, 96f );
			block.Renderer = go.AddComponent<ModelRenderer>();
			block.Collider = go.AddComponent<ModelCollider>();
			go.AddComponent<Rigidbody>().MotionEnabled = false;
			Ownable.Set( go, world.Caller );
			go.Enabled = true;
			block.Rebuild();

			var driver = BlueprintPasteDriver.For( Game.ActiveScene );
			check.True( driver.IsValid(), "native paste driver exists" );
			if ( !driver.IsValid() ) return check.Result();

			var warm = QueuePaste( check, world, go, true, 480f, "cached recipe" );
			if ( warm is not null )
			{
				check.Equal( null, warm.Prepare(), "cached recipe prepares" );
				check.True( warm.IsPrepared && warm.Warmup is { IsCompletedSuccessfully: true },
					"cached recipe has completed native readiness before its first turn" );
				var turn = new BlueprintPasteBudget
				{
					Roots = 1, Objects = 1, AtLeastOne = true, OneItem = true,
					DeadlineMs = BlueprintClock.Now() - 1.0
				};
				var finished = warm.Step( turn );
				check.True( !finished && !warm.IsDone && !warm.IsCancelled && warm.Warmup is null &&
					turn.Items == 1 && turn.Rooted == 0 && turn.Spent == 0 && warm.Spawned == 0 &&
					warm.Roots.Count == 1 && warm.Roots[0].IsValid() && !warm.Roots[0].Enabled,
					"expired CPU window spends one readiness item and leaves the cached root disabled" );
				// The normal driver can admit the spawn on the next healthy turn.
				for ( int i = 0; i < 8 && !warm.IsDone; i++ ) driver.StepPastes();
				check.True( warm.IsDone && !warm.IsCancelled && warm.Spawned == 1 &&
					warm.Roots.Count == 1 && warm.Roots[0].Enabled, "cached native warmup releases the real paste" );
				if ( !warm.IsDone ) warm.Cancel();
			}

			// Change only the recipe and copy in this same script turn. The new key
			// cannot be materialized by BuilderProp.OnUpdate before the paste step.
			bool uncached = false;
			for ( int i = 0; i < 32 && !uncached; i++ )
			{
				block.Size = new Vector3( 17f + i, 43f, 91f );
				uncached = block.TryGetKey( out var key ) && !BuilderModelCache.Contains( key );
			}
			check.True( uncached, "found uncached native Builder recipe without clearing the cache" );
			if ( !uncached ) return check.Result();

			var pending = QueuePaste( check, world, go, false, 960f, "uncached recipe" );
			if ( pending is not null )
			{
				for ( int i = 0; i < 4 && !pending.IsPrepared && !pending.IsDone; i++ ) driver.StepPastes();
				driver.StepPastes();
				check.True( pending.IsPrepared && !pending.IsDone && pending.Spawned == 0 &&
					pending.Warmup is { IsCompleted: false } &&
					pending.Roots.Count == 1 && pending.Roots.All( root => root.IsValid() && !root.Enabled ),
					"real pending native warmup keeps the prepared root disabled" );
				var roots = pending.Roots.ToList();
				pending.Cancel();
				driver.StepPastes();
				check.True( pending.IsDone && pending.IsCancelled && pending.Spawned == 0 &&
					roots.All( root => !root.IsValid() || root.IsDestroyed || BlueprintRemoval.IsPending( root ) ),
					"cancelled pending paste retires the exact root without releasing it" );
			}
		}
		finally { world.Clean(); }
		return check.Result();
	}

	static BlueprintPasteJob QueuePaste( BlueprintCheck check, BlueprintTestWorld world, GameObject go,
		bool cached, float height, string phase )
	{
		var session = BlueprintCallers.For( world.Caller );
		var previous = session.Clip;
		var copied = world.Copy( go );
		check.Equal( null, copied, phase + " native block copy" );
		if ( copied is not null ) return null;
		var clip = session.Clip;
		check.True( world.LastCount == 1 && clip is not null && clip != previous && clip.Spawner.BuilderBlocks.Keys.Count == 1,
			phase + " clip has a native Builder key" );
		if ( clip is null || clip == previous || clip.Spawner.BuilderBlocks.Keys.Count != 1 ) return null;
		var key = clip.Spawner.BuilderBlocks.Keys.First();
		var ready = BuilderModelCache.Contains( key ) == cached;
		check.True( ready, phase + " captured key has the intended native cache state" );
		if ( !ready ) return null;
		var result = world.Paste( Vector3.Up * height );
		check.Equal( null, result, phase + " admitted to actual paste driver" );
		if ( result is not null ) return null;
		check.True( session.Job is not null, phase + " paste job exists" );
		return session.Job;
	}
}
