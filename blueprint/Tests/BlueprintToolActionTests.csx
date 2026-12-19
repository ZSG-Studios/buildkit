/// <summary>
/// The tool's paste RPC runs the whole action chain on the host: the paste's roots are tracked, so
/// tool action listeners (Sandbox's, a host game's cost or access rules) see exactly what the paste
/// created in IToolActionEvents.PostActionData.CreatedObjects. A refused paste posts nothing.
/// </summary>
public static class BlueprintToolActionTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -1 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "blueprint_test_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		var listenerObject = new GameObject( true, "blueprint_test_tool_listener" );
		var listener = listenerObject.AddComponent<BlueprintTestToolListener>();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );

			// Nothing held: the paste is refused and no post-action fires.
			tool.RequestPaste( default, 0f, true, true, true );
			check.Equal( 0, listener.Posted, "a refused paste posts no tool action" );

			check.Equal( null, world.Copy( a ), "the contraption copies" );
			tool.RequestPaste( default, 0f, true, true, true );
			var job = BlueprintCallers.For( world.Caller ).Job;
			check.True( job is not null, "the tool's paste is queued" );
			if ( job is null ) return check.Result();
			world.Track( job.Roots );

			check.Equal( 1, listener.Posted, "the paste posts one tool action" );
			check.Equal( 2, listener.Created?.Count ?? 0, "it reports both pasted roots as created" );
			check.True( listener.Created is not null && listener.Created.All( x => job.Roots.Contains( x ) ), "the created objects are the paste's roots" );

			job.RunToEnd();
			check.True( job.Roots.All( x => x.IsValid() && x.Enabled ), "the tool's paste finishes" );

			// Loading a file: the owner holds it only once the host accepts the upload.
			var text = world.LastText;
			check.True( tool.CopyText is null, "the tool holds nothing yet" );
			BlueprintPolicy.Current().Allow = ( Connection c ) => "blueprint.refuse.not_allowed";
			check.Equal( null, tool.Use( text ), "the text itself is a blueprint" );
			check.True( tool.CopyText is null, "an upload the host refused is not held, so no ghost or paste hint" );
			BlueprintPolicy.Current().Allow = null;

			check.Equal( null, tool.Use( text ), "the upload starts" );
			check.Equal( text, tool.CopyText, "an upload the host accepted is held" );
			check.Equal( 2, tool.CopyCount, "with its two roots" );

			// A refused second upload, of a different blueprint, keeps the first, which is what the host
			// still has too.
			var c = world.Prop( new Vector3( 120f, 0f, 0f ) );
			var origin = new Transform( a.WorldPosition );
			var bigger = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { a, b, c }, origin ), origin );
			check.True( bigger != text, "the second blueprint differs from the first" );

			BlueprintPolicy.Current().MaxObjects = 2;
			check.Equal( null, tool.Use( bigger ), "a second, bigger upload starts" );
			check.Equal( text, tool.CopyText, "the refused second upload leaves the first held" );
			check.Equal( 2, tool.CopyCount, "with the first one's two roots" );
			check.Equal( text, BlueprintCallers.For( world.Caller ).Clip?.Data?.Text, "the host also keeps the first" );
			check.Equal( 0, tool.Clipboard.PendingCount, "the refused upload no longer waits" );

			BlueprintPolicy.Current().MaxObjects = 500;
			check.Equal( null, tool.Use( bigger ), "the bigger upload starts again under the default limit" );
			check.Equal( bigger, tool.CopyText, "the accepted second upload replaces the first" );
			check.Equal( 3, tool.CopyCount, "with its three roots" );
			check.Equal( bigger, BlueprintCallers.For( world.Caller ).Clip?.Data?.Text, "the host holds the same one" );

			check.Equal( "blueprint.refuse.bad_file", tool.Use( "not json" ), "bad text is refused locally" );
			check.Equal( bigger, tool.CopyText, "and changes nothing" );
			check.Equal( 0, tool.Clipboard.PendingCount, "nothing waits for a refusal made locally" );
		}
		finally
		{
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
			world.Clean();
		}

		return check.Result();
	}
}
