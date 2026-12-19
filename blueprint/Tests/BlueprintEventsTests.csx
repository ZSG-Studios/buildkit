/// <summary>
/// The paste's other refusals and hand-offs: a spawn listener that cancels refuses it (not_allowed), a
/// blueprint with no readable objects is empty, one whose packages aren't installed yet is loading, and
/// none of them queue anything. A player who left loses their state and their running paste.
/// </summary>
public static class BlueprintEventsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 12 );
		var policy = BlueprintPolicy.Current();
		var blockerObject = new GameObject( true, "blueprint_test_spawn_blocker" );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			var text = world.LastText;

			// A spawn listener (Sandbox's limits, BuilderPolicy, a host game) cancels the paste.
			var blocker = blockerObject.AddComponent<BlueprintTestSpawnBlocker>();
			check.Equal( "blueprint.refuse.not_allowed", world.Paste( new Vector3( 0f, 0f, 300f ) ), "a cancelled spawn event refuses the paste" );
			check.Equal( 1, blocker.Refused, "the listener was asked once" );
			check.True( BlueprintCallers.For( world.Caller ).Job is null, "a cancelled paste queues nothing" );
			blockerObject.DestroyImmediate();
			blockerObject = null;

			// Entries that aren't objects read as nothing.
			check.Equal( null, world.Upload( "{\"Objects\":[1,\"x\"]}", policy.ChunkChars ), "a blueprint of non-objects uploads" );
			check.Equal( "blueprint.refuse.empty", world.Paste( new Vector3( 0f, 0f, 300f ) ), "pasting it is refused as empty" );
			check.True( BlueprintCallers.For( world.Caller ).Job is null, "an empty paste queues nothing" );

			// A blueprint whose packages are still installing (or failed to) can't paste yet.
			var withPackage = System.Text.Json.Nodes.JsonNode.Parse( text ).AsObject();
			withPackage["Packages"] = new System.Text.Json.Nodes.JsonArray( "buildkittest.nosuchpackage" );
			check.Equal( null, world.Upload( withPackage.ToJsonString(), policy.ChunkChars ), "a blueprint with a package uploads" );
			var pending = world.Paste( new Vector3( 0f, 0f, 300f ) );
			check.True( pending == "blueprint.refuse.loading" || pending == "blueprint.refuse.packages", "a blueprint without its packages is refused: " + pending );
			check.True( BlueprintCallers.For( world.Caller ).Job is null, "it queues nothing" );

			// A paste of someone who left is cancelled and their state dropped on the next action.
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "the real copy uploads" );
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "it pastes" );
			var session = BlueprintCallers.For( world.Caller );
			var job = session.Job;
			check.True( job is not null && !job.IsDone, "the paste is running" );

			var gone = Guid.NewGuid();
			BlueprintCallers.Adopt( gone, session );
			BlueprintCallers.Adopt( world.Caller.Id, new BlueprintCaller() );
			var before = BlueprintCallers.Count();
			check.Equal( null, world.Copy( a ), "another player's copy runs" );
			check.Equal( before - 1, BlueprintCallers.Count(), "the departed player's state is dropped" );
			check.True( job is not null && job.IsDone && job.IsCancelled, "the departed player's paste is cancelled" );
			check.True( job is not null && job.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "its objects are removed" );
		}
		finally
		{
			if ( blockerObject.IsValid() ) blockerObject.DestroyImmediate();
			world.Clean();
		}

		return check.Result();
	}
}
