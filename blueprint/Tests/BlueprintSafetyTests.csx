/// <summary>
/// A paste never strands its player or leaves objects nobody can undo: a paste whose runner is gone
/// (the scene changed, or the runner was removed) no longer keeps its player busy, removing a runner
/// cancels what it held, and a queued paste read after its player put the toolgun away is dropped. The
/// tool's crosshair shows what the host would refuse: the original position when the host turned it
/// off, and any paste while one is running.
/// </summary>
public static class BlueprintSafetyTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -13 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var scene = Game.ActiveScene;
		var policy = BlueprintPolicy.Current();
		var holders = new List<GameObject>();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the pair copies" );
			var session = BlueprintCallers.For( world.Caller );

			// The runner goes away with a paste queued: the player is free again and the paste is cancelled.
			policy.MaxRunningPastes = 1;
			var driver = BlueprintPasteDriver.For( scene );
			var blocker = new BlueprintPasteJob( scene, world.Caller, session.Clip.Data, new Transform( world.Base + new Vector3( 0f, 0f, 300f ) ), true, true );
			check.Equal( null, blocker.Prepare(), "a paste takes the only run slot" );
			world.Track( blocker.Roots );
			driver.Run( blocker );

			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 500f ) ), "a paste is taken" );
			var queued = session.Job;
			check.True( queued is { IsPrepared: false, IsDone: false }, "and waits in line" );
			check.True( session.IsPasting, "its player is pasting" );

			driver.GameObject.DestroyImmediate();
			check.True( queued is { IsOrphaned: true }, "with its runner gone the paste can't finish" );
			check.True( !session.IsPasting, "so its player isn't kept busy" );
			check.True( queued is { IsDone: true, IsCancelled: true }, "and the paste is cancelled" );
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 700f ) ), "the player pastes again" );
			world.RunPaste();

			// Removing every runner cancels what they held, read or not.
			driver = BlueprintPasteDriver.For( scene );
			var running = new BlueprintPasteJob( scene, world.Caller, session.Clip.Data, new Transform( world.Base + new Vector3( 0f, 0f, 900f ) ), true, true );
			check.Equal( null, running.Prepare(), "a paste is read" );
			world.Track( running.Roots );
			driver.Run( running );
			session.Job = null;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 1100f ) ), "another waits" );
			var waiting = session.Job;
			BlueprintPasteDriver.StopAll( scene );
			check.True( running.IsDone && running.IsCancelled, "the running paste is cancelled" );
			check.True( running.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "and what it read is removed" );
			check.True( waiting is { IsDone: true, IsCancelled: true }, "the waiting one too" );
			check.True( !session.IsPasting, "its player is free" );

			// A queued paste read after the tool is gone is dropped, with nothing left behind.
			var holder = new GameObject( player.GameObject, true, "blueprint_test_safety_tool" );
			holders.Add( holder );
			var tool = holder.AddComponent<BlueprintTool>( false );
			driver = BlueprintPasteDriver.For( scene );
			var slot = new BlueprintPasteJob( scene, world.Caller, session.Clip.Data, new Transform( world.Base + new Vector3( 0f, 0f, 1300f ) ), true, true );
			check.Equal( null, slot.Prepare(), "a paste takes the run slot" );
			world.Track( slot.Roots );
			driver.Run( slot );

			tool.RequestPaste( default, 0f, true, true, true );
			var late = session.Job;
			check.True( late is { IsPrepared: false, IsDone: false }, "the tool's paste waits in line" );
			holder.DestroyImmediate();
			slot.Cancel();
			driver.NewTick();
			driver.StepPastes();
			check.True( late is { IsDone: true, IsCancelled: true }, "read without its tool, the paste is dropped" );
			check.Equal( "blueprint.refuse.dropped", late?.Refusal, "saying why" );
			check.True( late is not null && late.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "nothing it read stays in the world" );
			check.True( !scene.GetAllComponents<BlueprintUndoBundle>().Any( x => !x.GameObject.IsDestroyed && late is not null && x.Members.Any( m => late.Roots.Contains( m ) ) ), "and no undo bundle is left for it" );
			policy.MaxRunningPastes = 8;

			// The crosshair: the original position when the host turned it off, and any paste while one runs.
			var aimHolder = new GameObject( player.GameObject, true, "blueprint_test_safety_aim" );
			holders.Add( aimHolder );
			var aim = aimHolder.AddComponent<BlueprintTool>( false );
			check.Equal( null, aim.Use( world.LastText ), "the tool loads the pair" );
			aim.PasteAtOriginal = true;
			aim.ShareHostState();
			check.True( aim.HostAllowsOriginal, "the host allows the original position by default" );
			check.True( aim.CanPlace( default ), "so a paste there is valid" );

			policy.AllowOriginalPosition = false;
			aim.ShareHostState();
			check.True( !aim.HostAllowsOriginal, "the tool learns the host turned it off" );
			check.True( !aim.CanPlace( default ), "and the crosshair shows the refusal" );
			policy.AllowOriginalPosition = true;
			aim.ShareHostState();

			aim.PasteTotal = 5;
			aim.PasteDone = 2;
			check.True( !aim.CanPlace( default ), "while a paste runs, another is refused" );
			aim.PasteDone = 5;
			check.True( aim.CanPlace( default ), "once it is in, pasting is valid again" );
		}
		finally
		{
			foreach ( var holder in holders )
			{
				if ( holder.IsValid() ) holder.DestroyImmediate();
			}

			world.Clean();
		}

		return check.Result();
	}
}
