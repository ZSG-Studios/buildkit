/// <summary>
/// Rate limits on what a blueprint costs the host beyond copies and pastes: uploads wait for the
/// policy's UploadCooldown (a start refused before it begins doesn't start it, and one refused for the
/// cooldown drops the upload still coming in), and MaxRunningPastes caps the pastes running at once,
/// of every player together.
/// </summary>
public static class BlueprintRateLimitsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -8 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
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

			// Server-wide paste cap. The tests run no ticks, so a started paste keeps running.
			var scene = Game.ActiveScene;
			policy.MaxRunningPastes = 1;
			check.Equal( 0, BlueprintPasteDriver.Running( scene ), "no paste runs yet" );
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "a paste starts under the cap" );
			check.Equal( 1, BlueprintPasteDriver.Running( scene ), "and runs" );

			// The paste goes on without this player waiting on it, as another player's would.
			session.Job = null;
			check.Equal( "blueprint.refuse.server_busy", world.Paste( new Vector3( 0f, 0f, 600f ) ), "a paste over the server-wide cap is refused" );
			check.Equal( 1, BlueprintPasteDriver.Running( scene ), "and starts nothing" );

			policy.MaxRunningPastes = 2;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "a raised cap lets it start" );
			check.Equal( 2, BlueprintPasteDriver.Running( scene ), "two pastes run" );

			session.Job = null;
			policy.MaxRunningPastes = 0;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 900f ) ), "with no cap any number may run" );
			check.Equal( 3, BlueprintPasteDriver.Running( scene ), "three pastes run" );

			BlueprintPasteDriver.StopAll( scene );
			check.Equal( 0, BlueprintPasteDriver.Running( scene ), "stopped runners no longer count" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
