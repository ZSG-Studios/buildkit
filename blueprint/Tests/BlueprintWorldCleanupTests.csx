/// <summary>Driver-completed pastes outlive the caller's job slot but belong to this test world.</summary>
public static class BlueprintWorldCleanupTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -3 );
		var unrelated = new GameObject( true, "blueprint_test_prop" );
		var pasted = new List<GameObject>();
		var cleaned = false;
		try
		{
			var source = world.Prop( Vector3.Zero );
			check.Equal( null, world.Copy( source ), "copy the fixture root" );
			for ( var i = 1; i <= 2; i++ )
			{
				var refusal = world.Paste( new Vector3( 0f, 0f, 300f * i ) );
				check.Equal( null, refusal, "queued paste accepted" );
				if ( refusal is not null ) return check.Result();
				var session = BlueprintCallers.For( world.Caller );
				var job = session.Job;
				var driver = BlueprintPasteDriver.Find( Game.ActiveScene );
				check.True( job is not null && driver is not null && job.Roots.Count == 0, "admission has no roots to snapshot" );
				if ( job is null || driver is null ) return check.Result();
				for ( var step = 0; step < 20 && !job.IsDone; step++ )
				{
					driver.NewTick();
					driver.StepPastes();
				}
				pasted.AddRange( job.Roots );
				check.True( job.IsDone && !job.IsCancelled && !driver.Holds( job ) && job.Roots.Count == 1,
					"one completed root has left the driver" );
				if ( !job.IsDone ) return check.Result();
				session.Job = null;
			}

			check.True( pasted.Count == 2 && pasted[0] != pasted[1] && pasted.All( x => x.IsValid() && !x.IsDestroyed ),
				"both detached pastes are live before cleanup" );
			if ( pasted.Count == 2 ) unrelated.Name = pasted[0].Name;
			world.Clean();
			cleaned = true;
			check.True( !source.IsValid() || source.IsDestroyed, "fixture source removed" );
			check.True( pasted.All( x => !x.IsValid() || x.IsDestroyed ), "both completed pastes removed or pending frame-end destruction" );
			check.True( unrelated.IsValid() && !unrelated.IsDestroyed && unrelated.Enabled, "same-name object outside the fixture survives" );
		}
		finally
		{
			if ( !cleaned ) world.Clean();
			foreach ( var root in pasted )
			{
				if ( root.IsValid() && !root.IsDestroyed ) root.Destroy();
			}
			if ( unrelated.IsValid() && !unrelated.IsDestroyed ) unrelated.Destroy();
		}

		return check.Result();
	}
}
