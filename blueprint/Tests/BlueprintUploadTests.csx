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

			check.Equal( "blueprint.refuse.no_copy", world.Paste( world.PasteAt( new Vector3( 0f, 0f, 300f ) ) ).Reason, "nothing to paste before an upload" );

			// Small chunks so the upload takes several messages.
			policy.ChunkChars = 1000;
			var result = Upload( world, text, 1000 );
			check.True( result is { Done: true, Count: 3 }, "a whole upload is ready with its three objects" );

			var pasted = world.Paste( world.PasteAt( new Vector3( 0f, 0f, 300f ) ) );
			check.Equal( null, pasted.Reason, "an uploaded blueprint pastes" );
			check.Equal( 3, pasted.Total, "with all its objects" );
			world.Job?.RunToEnd();

			// A partial upload is not ready
			var chunks = BlueprintChunks.Split( text, 1000 );
			hooks.UploadBegin( world.Caller, text.Length, chunks.Count );
			var partial = hooks.UploadChunk( world.Caller, 0, chunks[0] );
			check.True( partial is { Refused: false, Done: false }, "a first chunk is accepted but not done" );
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
			check.Equal( "blueprint.refuse.too_many", Upload( world, text, 1000 ).Reason, "a blueprint over the object limit is refused" );
			policy.MaxObjects = 500;

			var junk = new string( 'x', 1500 );
			check.Equal( "blueprint.refuse.bad_file", Upload( world, junk, 1000 ).Reason, "an upload that isn't a blueprint is refused" );

			var empty = "{\"Objects\":[]}";
			check.Equal( "blueprint.refuse.bad_file", Upload( world, empty, 1000 ).Reason, "an empty blueprint is refused" );

			// The last good blueprint is still held after refused uploads
			world.Job?.RunToEnd();
			check.Equal( null, world.Paste( world.PasteAt( new Vector3( 0f, 0f, 600f ) ) ).Reason, "the last good blueprint still pastes" );
			world.Job?.RunToEnd();

			check.True( hooks.Clear( world.Caller ) is { Done: true }, "Clear succeeds" );
			check.Equal( "blueprint.refuse.no_copy", world.Paste( world.PasteAt( new Vector3( 0f, 0f, 900f ) ) ).Reason, "after Clear there is nothing to paste" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}

	static BlueprintResult Upload( BlueprintTestWorld world, string text, int size )
	{
		var hooks = BlueprintHost.Hooks();
		var chunks = BlueprintChunks.Split( text, size );
		var begin = hooks.UploadBegin( world.Caller, text.Length, chunks.Count );
		if ( begin.Refused ) return begin;

		BlueprintResult last = null;
		for ( var i = 0; i < chunks.Count; i++ )
		{
			last = hooks.UploadChunk( world.Caller, i, chunks[i] );
			if ( last.Refused ) return last;
		}

		return last;
	}
}
