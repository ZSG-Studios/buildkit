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
