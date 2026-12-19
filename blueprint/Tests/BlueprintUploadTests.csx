/// <summary>
/// Chunked client-to-host uploads: a whole upload becomes the player's blueprint and pastes; size,
/// object count, chunk and content limits are refused; clearing forgets the blueprint.
/// </summary>
public static class BlueprintUploadTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 10 );
		var hooks = BlueprintHost.Hooks();
		var policy = BlueprintPolicy.Current();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			var c = world.Prop( new Vector3( 120f, 0f, 0f ) );
			var origin = new Transform( a.WorldPosition );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { a, b, c }, origin ), origin );

			check.Equal( "blueprint.refuse.no_copy", world.Paste( new Vector3( 0f, 0f, 300f ) ), "nothing to paste before an upload" );

			// Small chunks so the upload takes several messages.
			policy.ChunkChars = 1000;
			check.True( text.Length > 2000, "the test blueprint spans several chunks" );
			check.Equal( null, world.Upload( text, 1000 ), "a whole upload is accepted" );
			check.True( world.LastDone, "it is ready after the last chunk" );
			check.Equal( 3, world.LastCount, "with its three objects" );

			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "an uploaded blueprint pastes" );
			check.Equal( 3, world.LastTotal, "with all its objects" );
			world.RunPaste();

			// A partial upload is not ready
			var chunks = BlueprintChunks.Split( text, 1000 );
			hooks.UploadBegin( world.Caller, text.Length, chunks.Count );
			var partial = hooks.UploadChunk( world.Caller, 0, chunks[0] );
			check.True( !partial.Refused && !partial.Done, "a first chunk is accepted but not done" );
			check.Equal( 1, partial.Count, "it counts the chunks in" );

			// Limits
			policy.MaxChars = text.Length - 1;
			check.Equal( "blueprint.refuse.too_big", hooks.UploadBegin( world.Caller, text.Length, chunks.Count ).Reason, "an upload over the size limit is refused" );
			policy.MaxChars = 8_000_000;

			check.Equal( "blueprint.refuse.bad_transfer", hooks.UploadBegin( world.Caller, text.Length, chunks.Count + 5 ).Reason, "a wrong chunk count is refused" );
			check.Equal( "blueprint.refuse.bad_transfer", hooks.UploadChunk( world.Caller, 0, chunks[0] ).Reason, "chunks after a refused start are refused" );

			hooks.UploadBegin( world.Caller, text.Length, chunks.Count );
			check.Equal( "blueprint.refuse.bad_transfer", hooks.UploadChunk( world.Caller, chunks.Count, "x" ).Reason, "a chunk past the end is refused" );

			policy.MaxObjects = 2;
			check.Equal( "blueprint.refuse.too_many", world.Upload( text, 1000 ), "a blueprint over the object limit is refused" );
			policy.MaxObjects = 500;

			check.Equal( "blueprint.refuse.bad_file", world.Upload( new string( 'x', 1500 ), 1000 ), "an upload that isn't a blueprint is refused" );
			check.Equal( "blueprint.refuse.bad_file", world.Upload( "{\"Objects\":[]}", 1000 ), "an empty blueprint is refused" );

			// The last good blueprint is still held after refused uploads
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "the last good blueprint still pastes" );
			world.RunPaste();

			check.True( hooks.Clear( world.Caller ).Done, "Clear succeeds" );
			check.Equal( "blueprint.refuse.no_copy", world.Paste( new Vector3( 0f, 0f, 900f ) ), "after Clear there is nothing to paste" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
