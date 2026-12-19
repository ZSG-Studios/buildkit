/// <summary>
/// Chip work that used to escape the time budgets, and fairness inside one owner: chat runs wait
/// for the chip's next turn once its owner's (or the server's) chip time is spent, even when a
/// chip's own soft allowance is larger; busy chips of one owner take turns least recently run
/// first; pasted chips compile within the owner's compile rate (cached programs are free); turn
/// lists aren't kept per owner; the player lookup is read once per tick; holograms carry a synced
/// look (model and colour) for clients.
/// </summary>
public static class CircuitChipFairnessTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			CircuitLimits.Reset();
			Stage( check, "Chat", () => Chat( check, rig ) );
			Stage( check, "Order", () => Order( check, rig ) );
			Stage( check, "Loads", () => Loads( check, rig ) );
			Stage( check, "Players", () => Players( check ) );
			Stage( check, "Holograms", () => Holograms( check, rig ) );
			Stage( check, "Defaults", () => Defaults( check ) );
		}
		finally
		{
			policy.Reset();
			CircuitPolicy.Current().Reset();
			CircuitLimits.Reset();
			CircuitChipSystem.State().ChatSpeakers.Clear();
			rig.Dispose();
		}

		return check.Result();
	}

	static void Stage( CircuitCheck check, string name, System.Action run )
	{
		try
		{
			run();
		}
		catch ( Exception exception )
		{
			check.True( false, $"{name} threw: {exception.Message}" );
		}
		finally
		{
			CircuitChipPolicy.Current().Reset();
			CircuitLimits.Reset();
			CircuitSystem.Prune();
		}
	}

	// A chat line runs a listening chip only while its owner's chip time lasts; the others get it
	// on their next turn. A large per-chip soft allowance doesn't raise the owner's budget.
	static void Chat( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		state.ChatSpeakers.Clear();
		var source = "@persist Heard Last:string\nif (first()) { runOnChat(1) }\nif (chatClk()) { Heard++\nLast = lastSaid() }";
		var chips = new List<CircuitChipComponent>();
		for ( var i = 0; i < 3; i++ ) chips.Add( rig.Chip( source, new Vector3( i * 30, 0, 2600 ) ) );
		check.True( chips.All( x => CircuitChipSystem.Machine( x )?.HearsChat == true ), "the chips listen to chat" );

		CircuitSystem.Step( 0.02f );
		policy.SoftTimePerTickMs = 50;
		policy.TimeBurstMs = 1000000;
		policy.OwnerTimePerTickMs = 0.0001f;
		policy.ServerTimePerTickMs = 0;
		var held = state.ChatsHeld;
		CircuitChipSystem.ChatAll( Connection.Local, "hello" );
		var heard = chips.Count( x => CircuitChipTestRig.Number( x, "Heard" ) == 1 );
		check.True( heard <= 1, $"once its owner's time is spent, the other chips don't run now ({heard} ran)" );
		check.Equal( 3 - heard, chips.Count( x => CircuitChipSystem.Machine( x ).PendingSaid == "hello" ), "they hold the line" );
		check.True( state.ChatsHeld - held >= 3 - heard, "counted as held" );

		policy.Reset();
		CircuitSystem.Step( 0.02f );
		CircuitSystem.Step( 0.02f );
		CircuitSystem.Step( 0.02f );
		check.True( chips.All( x => CircuitChipTestRig.Number( x, "Heard" ) == 1 ), "the held line reaches them on their next turn: " + string.Join( ",", chips.Select( x => CircuitChipTestRig.Number( x, "Heard" ) ) ) );
		check.True( chips.All( x => CircuitChipTestRig.Text( x, "Last" ) == "hello" ), "with its text" );
		check.True( chips.All( x => CircuitChipSystem.Machine( x ).PendingSaid is null ), "and none is left waiting" );

		foreach ( var chip in chips ) chip.GameObject.Destroy();
		state.ChatSpeakers.Clear();
	}

	// With many busy chips of one owner and one turn per tick, each chip runs in its turn about
	// every (chips) ticks, however many other components think; not in bursts of the ones that
	// happen to follow the think pass's rotating start. Turn lists aren't kept between ticks.
	static void Order( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var timers = new List<CircuitComponent>();
		for ( var i = 0; i < 100; i++ ) timers.Add( rig.Circuit.Spawn( "gate.timer", new Vector3( (i % 10) * 20, (i / 10) * 20, 2800 ) ) );
		var chips = new List<CircuitChipComponent>();
		for ( var i = 0; i < 10; i++ ) chips.Add( rig.Chip( "@persist N\nevent tick() { N++ }", new Vector3( i * 30, 0, 3000 ) ) );

		policy.SoftTimePerTickMs = 0.0001f;
		policy.TimeBurstMs = 1000000;
		policy.OwnerTimePerTickMs = 0.0001f;
		policy.ServerTimePerTickMs = 0;
		var start = chips.Select( x => CircuitChipTestRig.Number( x, "N" ) ).ToList();
		rig.Run( 40, 0.02f );
		var turns = chips.Select( ( x, i ) => CircuitChipTestRig.Number( x, "N" ) - start[i] ).ToList();
		check.True( turns.Min() >= 3, "every chip gets about a tenth of 40 one-turn ticks: " + string.Join( ",", turns ) );
		check.True( turns.Max() - turns.Min() <= 2, "and none many more than the others: " + string.Join( ",", turns ) );
		check.True( chips.All( x => CircuitChipSystem.Machine( x ).LastTurnTick > 0 ), "each remembers its last turn" );
		check.Equal( 0, CircuitChipSystem.State().Turns.Count, "no owner's turn list is kept after the pass" );
		check.Equal( 0, CircuitChipSystem.State().TurnOwners.Count, "nor the owners" );

		policy.Reset();
		foreach ( var chip in chips ) chip.GameObject.Destroy();
		foreach ( var timer in timers ) timer.GameObject.Destroy();
	}

	// A chip that arrives with a program (pasted, duplicated, loaded) compiles within its owner's
	// CompilesPerSecond and the chip time; the rest wait and start on later ticks. A program
	// already compiled is free.
	static void Loads( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		CircuitLimits.Reset();
		CircuitChipSystem.ClearCache();
		policy.CompilesPerSecond = 2;
		CircuitSystem.Step( 0.02f );

		var chips = new List<CircuitChipComponent>();
		for ( var i = 0; i < 5; i++ ) chips.Add( Pasted( rig, "@persist N\nN = " + (i + 100), new Vector3( i * 30, 0, 3200 ) ) );
		check.Equal( 2, chips.Count( x => CircuitChipSystem.Machine( x ) is not null ), "only CompilesPerSecond pasted chips compile at once" );
		check.Equal( 3, chips.Count( x => state.Loads.Contains( x ) ), "the rest wait" );

		rig.Run( 3, 0.02f );
		check.Equal( 2, chips.Count( x => CircuitChipSystem.Machine( x ) is not null ), "and keep waiting within the same second" );

		var copies = new List<CircuitChipComponent>();
		for ( var i = 0; i < 3; i++ ) copies.Add( Pasted( rig, "@persist N\nN = 100", new Vector3( i * 30, 40, 3200 ) ) );
		check.True( copies.All( x => CircuitChipSystem.Machine( x ) is not null ), "copies of a cached program start at once, compile rate or not" );

		CircuitLimits.Compiles().Clear();
		policy.CompilesPerSecond = 0;
		rig.Run( 2, 0.02f );
		check.True( chips.All( x => CircuitChipSystem.Machine( x ) is not null ), "the waiting ones start once the rate allows" );
		check.Equal( 104.0, CircuitChipTestRig.Number( chips[4], "N" ), "running their own program" );
		check.Equal( 0, chips.Count( x => state.Loads.Contains( x ) ), "and nothing waits" );

		foreach ( var chip in chips.Concat( copies ) ) chip.GameObject.Destroy();
	}

	// A chip made the way a paste makes one: its source is set and its owner given before it is
	// enabled, without the tool's fresh mark.
	static CircuitChipComponent Pasted( CircuitChipTestRig rig, string source, Vector3 at )
	{
		var go = new GameObject( false, "circuit_test_pasted_chip" );
		go.WorldPosition = at;
		rig.Circuit.Keep( go );
		var chip = go.AddComponent<CircuitChipComponent>();
		chip.Source = source;
		chip.CatalogId = "chip";
		Ownable.Set( go, Connection.Local );
		go.Enabled = true;
		return chip;
	}

	// The pawn lookup (owner(), chat, button presses) walks the players at most once per tick.
	static void Players( CircuitCheck check )
	{
		var state = CircuitChipSystem.State();
		CircuitSystem.Step( 0.02f );
		var scans = state.PlayerScans;
		GameObject found = null;
		for ( var i = 0; i < 50; i++ ) found = CircuitChipSystem.PlayerObject( Connection.Local );
		check.True( found.IsValid(), "the local player's pawn is found" );
		check.True( state.PlayerScans - scans <= 1, $"50 lookups in one tick walk the players once ({state.PlayerScans - scans})" );
		CircuitSystem.Step( 0.02f );
		CircuitChipSystem.PlayerObject( Connection.Local );
		check.True( state.PlayerScans > scans, "a new tick reads them again" );
	}

	// Holograms carry their model and colour in a synced look, set before the first snapshot and on
	// every later change, so clients see what the host sees.
	static void Holograms( CircuitCheck check, CircuitChipTestRig rig )
	{
		var chip = rig.Chip( "@inputs Go\nif (first()) { holoCreate(1)\nholoColor(1, vec(255, 0, 0))\nholoCreate(2)\nholoModel(2, \"sphere\") }\nif (Go) { holoAlpha(1, 51) }", new Vector3( 0, 0, 3400 ) );
		var holograms = CircuitChipTestRig.Runtime( chip ).Holograms;
		var first = holograms.Get( 1 )?.GetComponent<CircuitChipHologram>();
		var second = holograms.Get( 2 )?.GetComponent<CircuitChipHologram>();
		check.True( first is not null && second is not null, "a hologram carries a synced look" );
		if ( first is null || second is null ) return;

		check.Equal( "cube", first.ModelName, "the default model" );
		check.Near( 1f, first.Tint.r, 0.01f, "holoColor's red" );
		check.Near( 0f, first.Tint.g, 0.01f, "and no green" );
		check.Equal( "sphere", second.ModelName, "holoModel reaches the look" );
		check.True( holograms.Get( 2 ).GetComponent<ModelRenderer>().Model == Model.Sphere, "and the host's renderer" );

		rig.Circuit.Feed( chip, "Go", true );
		check.Near( 0.2f, first.Tint.a, 0.01f, "holoAlpha reaches the look" );
		check.Equal( "cube", first.ModelName, "keeping the model" );

		second.ModelName = "plane";
		second.Apply();
		check.True( holograms.Get( 2 ).GetComponent<ModelRenderer>().Model == Model.Plane, "a client applies the synced model to its renderer" );
		chip.GameObject.Destroy();
	}

	// The 64-player defaults: one run can pass the chip lane by at most TimePerRunMs (5 ms), the
	// lane is 2.5 ms a step and an owner 1 ms, and a chip spends at most 1200 ops a tick.
	static void Defaults( CircuitCheck check )
	{
		var policy = new CircuitChipPolicy();
		check.Near( 5f, policy.TimePerRunMs, 0.001f, "TimePerRunMs bounds the one run a step always admits" );
		check.Near( 2.5f, policy.ServerTimePerTickMs, 0.001f, "the chip lane is 2.5 ms a step" );
		check.Near( 1f, policy.OwnerTimePerTickMs, 0.001f, "an owner's share is 1 ms" );
		check.Equal( 1200, policy.OpsPerTick, "and a chip's ops per tick 1200" );
		check.Near( 2f, policy.RemovedEventMsPerTick, 0.001f, "removed events share 2 ms a step" );
		check.True( policy.SoftOpsPerTick <= policy.OpsPerTick, "the soft average stays under the hard cap" );
	}
}
