/// <summary>
/// The spawn tool's host RPC runs the whole action chain for the local player: a cancelled tool
/// action places nothing; a placed component gets its copied settings, its owner, is enabled,
/// tracked for the post-action listeners and undone by the player's undo; every refusal (no
/// surface, unknown entry, a non-gate in the gate tool, a bad position, the component limit and
/// the spawn rate) places nothing and posts nothing.
/// </summary>
public static class CircuitSpawnToolActionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var policy = CircuitPolicy.Current();
		var maxComponents = policy.MaxComponentsPerPlayer;
		var spawnRate = policy.SpawnsPerSecond;
		var holder = new GameObject( player.GameObject, true, "circuit_test_spawn_tool" );
		var tool = holder.AddComponent<CircuitSpawnTool>( false );
		var gateTool = holder.AddComponent<CircuitGateTool>( false );
		var listener = rig.Object( "circuit_test_listener" ).AddComponent<CircuitTestListener>();
		try
		{
			CircuitLimits.Reset();
			policy.SpawnsPerSecond = 0;
			var surface = rig.Object( "circuit_test_surface", new Vector3( 0, 0, 500 ) );
			surface.Tags.Add( "world" );
			var point = new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };

			// A host game cancelling the action stops it before anything is made.
			listener.Cancel = true;
			gateTool.Spawn( point, "gate.counter", null );
			check.Equal( 1, listener.Started, "the tool action fired" );
			check.Equal( 0, listener.Posted, "a cancelled action posts nothing" );
			listener.Cancel = false;

			// Placed, configured, owned, enabled, tracked.
			gateTool.Spawn( point, "gate.counter", "{\"Step\":5}" );
			check.Equal( 1, listener.Posted, "a placement posts one tool action" );
			check.Equal( 1, listener.Created?.Count ?? 0, "and reports the one object it made" );
			var go = listener.Created?.FirstOrDefault();
			rig.Keep( go );
			var counter = go?.Components.Get<CircuitCounterGate>( FindMode.EverythingInSelf );
			check.True( counter is not null, "the tracked object is the counter" );
			check.True( go?.Enabled == true, "it's enabled" );
			check.Near( 5, counter?.Step ?? 0, 0.0001f, "the copied settings are applied" );
			check.Equal( Connection.Local.Id, counter?.Owner?.Id, "its owner is the player" );
			check.True( CircuitSystem.State().Live.Contains( counter ), "it joined the system" );

			// Refusals on a valid surface leave the counter as the next undo entry.
			var posted = listener.Posted;
			tool.Spawn( point, "gate.add", null );
			check.Equal( posted, listener.Posted, "Component refuses a gate" );
			gateTool.Spawn( point, "input.constant", null );
			check.Equal( posted, listener.Posted, "the gate tool won't place a non-gate" );
			check.True( go.IsValid() && !go.IsDestroyed, "both refusals leave the counter in place" );
			Player.RunUndo( Connection.Local );
			check.True( listener.Undone is { Count: 1 } && listener.Undone[0] == go, "one undo targets only the counter after both refusals" );
			check.True( !go.IsValid() || go.IsDestroyed, "the player's undo removes the counter" );

			// Refusals place and post nothing.
			tool.Spawn( default, "input.button", null );
			check.Equal( posted, listener.Posted, "no surface" );
			tool.Spawn( point, "gate.nope", null );
			check.Equal( posted, listener.Posted, "unknown entry" );
			var nowhere = new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform( new Vector3( float.NaN, 0, 0 ) ) };
			tool.Spawn( nowhere, "input.button", null );
			check.Equal( posted, listener.Posted, "a position that isn't a number" );

			// One owned component makes sure the limit below is at least 1 (0 would mean no limit).
			var owned = rig.Spawn( "gate.add" );
			Ownable.Set( owned.GameObject, Connection.Local );
			policy.MaxComponentsPerPlayer = CircuitLimits.Owned( Connection.Local );
			tool.Spawn( point, "input.button", null );
			check.Equal( posted, listener.Posted, "at the component limit" );
			policy.MaxComponentsPerPlayer = maxComponents;

			CircuitLimits.Reset();
			policy.SpawnsPerSecond = 1;
			tool.Spawn( point, "input.button", null );
			check.Equal( posted + 1, listener.Posted, "first spawn this second" );
			rig.Keep( listener.Created?.FirstOrDefault() );
			tool.Spawn( point, "input.button", null );
			check.Equal( posted + 1, listener.Posted, "the second is too fast" );

			// The gate tool places gates the same way.
			policy.SpawnsPerSecond = 0;
			gateTool.Spawn( point, "gate.and", null );
			check.Equal( posted + 2, listener.Posted, "the gate tool places a gate" );
			var gate = rig.Keep( listener.Created?.FirstOrDefault() );
			check.True( gate?.Components.Get<CircuitAndGate>( FindMode.EverythingInSelf ) is not null, "the gate it placed" );
		}
		finally
		{
			policy.MaxComponentsPerPlayer = maxComponents;
			policy.SpawnsPerSecond = spawnRate;
			CircuitLimits.Reset();
			holder.DestroyImmediate();
			rig.Dispose();
		}

		return check.Result();
	}
}
