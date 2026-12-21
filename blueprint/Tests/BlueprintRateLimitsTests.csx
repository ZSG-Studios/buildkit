/// <summary>
/// Rate limits on what a blueprint costs the host beyond copies and pastes: uploads wait for the
/// policy's UploadCooldown (a start refused before it begins doesn't start it, and one refused for the
/// cooldown drops the upload still coming in), and MaxRunningPastes caps the pastes running at once,
/// of every player together: later pastes wait in line and start on the tick a slot frees up.
/// </summary>
public static class BlueprintRateLimitsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -8 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
		var other = Guid.NewGuid();
		BlueprintPasteJob first = null;
		BlueprintOwners.State().Simulated.Add( other );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			var text = world.LastText;
			var session = BlueprintCallers.For( world.Caller );
			var chunks = BlueprintChunks.Count( text.Length, policy.ChunkChars );

			// Upload cooldown
			policy.UploadCooldown = 1000f;
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "the first upload is taken" );
			check.Equal( "blueprint.refuse.upload_cooldown", world.Upload( text, policy.ChunkChars ), "a second upload within the cooldown is refused" );
			check.Equal( text, session.Clip?.Data?.Text, "the first upload stays held" );

			session.LastUpload = -1e9;
			check.Equal( "blueprint.refuse.bad_transfer", hooks.UploadBegin( world.Caller, text.Length, chunks + 5 ).Reason, "a malformed start is refused" );
			check.True( !hooks.UploadBegin( world.Caller, text.Length, chunks ).Refused, "and doesn't start the cooldown" );
			check.True( session.Upload.IsActive, "the upload is coming in" );
			check.Equal( "blueprint.refuse.upload_cooldown", hooks.UploadBegin( world.Caller, text.Length, chunks ).Reason, "another start within the cooldown is refused" );
			check.True( !session.Upload.IsActive, "and drops the upload that was coming in" );
			check.Equal( "blueprint.refuse.bad_transfer", hooks.UploadChunk( world.Caller, 0, text.Substring( 0, System.Math.Min( text.Length, policy.ChunkChars ) ) ).Reason, "so its chunks are refused" );

			policy.UploadCooldown = 0f;
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "with no cooldown uploads follow each other" );
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "again" );

			// Server-wide paste cap: pastes over it wait in line instead of being refused. The tests run
			// no ticks, so the runner is stepped by hand. A request only puts the paste in line; it starts on
			// the next step.
			var scene = Game.ActiveScene;
			policy.MaxRunningPastes = 1;
			check.Equal( 0, BlueprintPasteDriver.Running( scene ), "no paste runs yet" );
			// A separate owner occupies the slot without replacing the authenticated caller's job.
			var driver = BlueprintPasteDriver.For( scene );
			first = new BlueprintPasteJob( scene, null, session.Clip.Data,
				new Transform( world.Base + Vector3.Up * 300f ), true, true ) { OwnerId = other };
			driver.Enqueue( first );
			check.True( first.ReadObjects == 0, "enqueue reads nothing" );
			policy.PastePerTick = 1;
			driver.NewTick();
			driver.StepPastes();
			check.Equal( 1, BlueprintPasteDriver.Running( scene ), "and runs" );
			check.True( first is not null && first.IsPrepared, "it was read on the next step" );

			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "a paste over the server-wide cap is taken" );
			var queued = session.Job;
			check.True( queued is not null && !queued.IsPrepared && queued.Roots.Count == 0, "but waits in line, nothing read yet" );
			check.Equal( 2, queued?.Total ?? 0, "its progress already knows the total" );
			check.Equal( 1, BlueprintPasteDriver.Running( scene ), "still one runs" );
			check.Equal( 1, BlueprintPasteDriver.Queued( scene ), "and one waits" );
			check.True( !hooks.Progress( world.Caller ).Done, "the queued paste shows as under way" );
			check.Equal( "blueprint.refuse.busy", world.Paste( new Vector3( 0f, 0f, 900f ) ), "its player still runs one paste at a time" );

			var guard = 0;
			while ( first is { IsDone: false } && guard++ < 20 ) driver.StepPastes();
			check.True( first is { IsDone: true, IsCancelled: false }, "the first paste finishes" );
			driver.NewTick();
			driver.StepPastes();
			check.True( queued is { IsPrepared: true }, "a free slot reads the queued paste" );
			check.Equal( 0, BlueprintPasteDriver.Queued( scene ), "nothing waits any more" );
			world.Track( queued?.Roots ?? new List<GameObject>() );
			guard = 0;
			while ( queued is { IsDone: false } && guard++ < 20 ) driver.StepPastes();
			check.True( queued is { IsDone: true, IsCancelled: false }, "and it finishes" );
			check.Equal( 2, queued?.Roots.Count( x => x.IsValid() && x.Enabled ) ?? 0, "with both props in" );

			session.Job = null;
			policy.MaxRunningPastes = 0;
			policy.PastePerTick = 1;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 1200f ) ), "with no cap a paste runs" );
			check.True( session.Job is { ReadObjects: 0 }, "the request reads nothing" );
			driver.Enqueue( new BlueprintPasteJob( scene, null, session.Clip.Data,
				new Transform( world.Base + Vector3.Up * 1500f ), true, true ) { OwnerId = other } );
			driver.NewTick();
			driver.StepPastes();
			check.Equal( 2, BlueprintPasteDriver.Running( scene ), "two pastes run" );

			BlueprintPasteDriver.StopAll( scene );
			check.Equal( 0, BlueprintPasteDriver.Running( scene ), "stopped runners no longer count" );
		}
		finally
		{
			if ( first is not null ) world.Track( first.Roots );
			try { world.Clean(); }
			finally { BlueprintOwners.State().Simulated.Remove( other ); }
		}

		return check.Result();
	}
}
