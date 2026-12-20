/// <summary>
/// Chip's bounds for many players: chips with tick work take turns within their owner's and the
/// server's time per tick (rotating, and late rather than lost); idle chips take no turn; input
/// runs over budget wait; scripted resets are rate limited and keep the quota debt; compiles are
/// cached; hologram counts are kept (with a server cap); chat reaches chips at a per-speaker rate;
/// chip sounds share the owner's sound window; model loads have a server cap; finds use the
/// physics query budget and keep only the nearest results.
/// </summary>
public static class CircuitChipScaleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			CircuitLimits.Reset();
			Stage( check, "Turns", () => Turns( check, rig ) );
			Stage( check, "Idle", () => Idle( check, rig ) );
			Stage( check, "Inputs", () => Inputs( check, rig ) );
			Stage( check, "Resets", () => Resets( check, rig ) );
			Stage( check, "Cache", () => Cache( check ) );
			Stage( check, "Holograms", () => Holograms( check, rig ) );
			Stage( check, "Chat", () => Chat( check, rig ) );
			Stage( check, "Sounds", () => Sounds( check, rig ) );
			Stage( check, "Finds", () => Finds( check, rig ) );
		}
		finally
		{
			policy.Reset();
			CircuitPolicy.Current().Reset();
			CircuitLimits.Reset();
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
	}

	// Budgets this small let exactly one chip run before they are spent.
	static void Tiny( CircuitChipPolicy policy, float owner, float server )
	{
		policy.SoftTimePerTickMs = 0.0001f;
		policy.TimeBurstMs = 1000000;
		policy.OwnerTimePerTickMs = owner;
		policy.ServerTimePerTickMs = server;
	}

	// Chips with tick work take turns: one owner's chips within OwnerTimePerTickMs, every chip
	// within ServerTimePerTickMs, owners in rotation, and a chip that waits runs later, not never.
	static void Turns( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		var source = "@persist N\nevent tick() { N++ }";
		var mine = new List<CircuitChipComponent>();
		for ( var i = 0; i < 4; i++ ) mine.Add( rig.Chip( source, new Vector3( i * 30, 0, 900 ) ) );
		var theirs = rig.Chip( source, new Vector3( 0, 40, 900 ), false );
		check.True( mine.All( x => x.Running ) && theirs.Running, "the chips run" );

		Tiny( policy, 0.0001f, 0 );
		var ran = state.TurnsRun;
		var waited = state.TurnsWaited;
		rig.Run( 1, 0.02f );
		check.Equal( 2L, state.TurnsRun - ran, "with the owner's time spent after one chip, each owner gets one turn" );
		check.Equal( 3L, state.TurnsWaited - waited, "the owner's other chips wait" );
		check.True( CircuitChipSystem.Spent( Connection.Local.Id ) > 0, "the owner's spend is kept for the tick" );

		rig.Run( 40, 0.02f );
		check.True( mine.All( x => CircuitChipTestRig.Number( x, "N" ) > 0 ), "every waiting chip gets a turn in time: " + string.Join( ",", mine.Select( x => CircuitChipTestRig.Number( x, "N" ) ) ) );
		check.True( mine.All( x => CircuitChipSystem.Machine( x ).PendingDelta >= 0 ), "waiting time is carried, not lost" );

		Tiny( policy, 0, 0.0001f );
		ran = state.TurnsRun;
		var first = state.Ring.At( 0 );
		rig.Run( 1, 0.02f );
		check.Equal( 1L, state.TurnsRun - ran, "with the server's time spent after one chip, one chip runs that tick" );
		check.True( state.Ring.Count == 2 && state.Ring.At( 0 ) != first, "the next tick starts with the owner after the one served" );

		var before = CircuitChipTestRig.Number( theirs, "N" );
		rig.Run( 6, 0.02f );
		check.True( CircuitChipTestRig.Number( theirs, "N" ) > before, "the other owner isn't starved by the first" );

		// Start with the local owner. Only that owner has turns after the first round.
		policy.Reset();
		policy.OwnerTimePerTickMs = 0;
		policy.ServerTimePerTickMs = 0;
		var other = CircuitSystem.OwnerOf( theirs );
		state.Ring.Served( other );
		ran = state.TurnsRun;
		rig.Run( 1, 0.02f );
		check.Equal( 5L, state.TurnsRun - ran, "all five turns run without owner or server caps" );
		check.True( state.Ring.At( 0 ) == other, "rotation follows the last turn across uneven rounds" );

		// An interval keeps its time across waits.
		policy.Reset();
		var timed = rig.Chip( "@persist N\nif (first()) { interval(100) }\nif (clk()) { N++ }", new Vector3( 0, 80, 900 ) );
		var machine = CircuitChipSystem.Machine( timed );
		machine.Wait( 0.2f );
		machine.Turn( 0 );
		check.Equal( 1.0, CircuitChipTestRig.Number( timed, "N" ), "an interval that came due while waiting runs on the next turn" );

		foreach ( var chip in mine ) chip.GameObject.Destroy();
		theirs.GameObject.Destroy();
		timed.GameObject.Destroy();
		policy.Reset();
		CircuitSystem.Prune();
	}

	// A chip with no tick work costs only its quota bookkeeping: it takes no turn.
	static void Idle( CircuitCheck check, CircuitChipTestRig rig )
	{
		var state = CircuitChipSystem.State();
		CircuitChipPolicy.Current().MaxChipsPerPlayer = 0;
		var chips = new List<CircuitChipComponent>();
		for ( var i = 0; i < 100; i++ ) chips.Add( rig.Chip( "@persist N\nN = 1", new Vector3( (i % 10) * 30, (i / 10) * 30, 1000 ) ) );
		check.True( chips.All( x => !CircuitChipSystem.Machine( x ).WantsTurn ), "a chip without intervals, timers, runOnTick or a tick event wants no turn" );

		var ran = state.TurnsRun;
		rig.Run( 3, 0.02f );
		check.True( chips.All( x => !CircuitSystem.State().Thinkers.Contains( x ) ), "an idle chip sleeps: it leaves the think pass" );
		var watch = System.Diagnostics.Stopwatch.StartNew();
		rig.Run( 50, 0.02f );
		var perTick = watch.Elapsed.TotalMilliseconds / 50;
		check.Equal( 0L, state.TurnsRun - ran, "idle chips take no turns" );
		CircuitChipSystem.RequestReset( chips[1] );
		check.True( CircuitSystem.State().Thinkers.Contains( chips[1] ), "a reset wakes it" );
		check.True( perTick < 2, $"a tick with 100 idle chips took {perTick:0.000} ms" );

		foreach ( var chip in chips ) chip.GameObject.Destroy();
		CircuitChipPolicy.Current().Reset();
		CircuitSystem.Prune();
	}

	// An input change while the owner's time is spent is held for the chip's next turn.
	static void Inputs( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var busy = rig.Chip( "@persist N\nevent tick() { N++ }", new Vector3( 0, 0, 1100 ) );
		var reader = rig.Chip( "@inputs A\n@persist N\nN = A", new Vector3( 40, 0, 1100 ) );
		Tiny( policy, 0.0001f, 0 );

		// The busy chip spends the owner's time in the tick the input arrives.
		var arrived = false;
		for ( var i = 0; i < 6 && !arrived; i++ )
		{
			rig.Circuit.Feed( reader, "A", 5.0 + i );
			arrived = CircuitChipSystem.Machine( reader ).InputsPending;
		}

		check.True( arrived, "an input change while the owner's time is spent waits" );
		var waiting = CircuitChipTestRig.Number( reader, "N" );
		policy.Reset();
		rig.Run( 2, 0.02f );
		check.True( !CircuitChipSystem.Machine( reader ).InputsPending, "and is handled on a later turn" );
		check.True( CircuitChipTestRig.Number( reader, "N" ) != waiting, "with the newest input" );

		busy.GameObject.Destroy();
		reader.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// reset() restarts the chip within its owner's compile rate, keeps the quota debt, and reuses the compiled program.
	static void Resets( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		CircuitLimits.Reset();
		policy.CompilesPerSecond = 1;

		var chip = rig.Chip( "@inputs R\n@persist N\nN++\nif (R) { reset() }", new Vector3( 0, 0, 1200 ) );
		var first = CircuitChipSystem.Machine( chip );
		var compiles = state.Compiles;

		rig.Circuit.Feed( chip, "R", 1.0 );
		check.True( state.Resets.Contains( chip ), "reset() asks for a restart" );
		first.Runtime.Quota.OpsDebt = 123;
		first.Runtime.Quota.TimeDebt = 4;
		CircuitSystem.Step( 0.02f );
		var second = CircuitChipSystem.Machine( chip );
		check.True( second is not null && second != first, "the chip restarts on its next tick" );
		check.Equal( 123.0, second?.Runtime.Quota.OpsDebt ?? -1, "keeping its ops debt" );
		check.Equal( 4.0, second?.Runtime.Quota.TimeDebt ?? -1, "and its time debt" );
		check.Equal( compiles, state.Compiles, "the unchanged program isn't compiled again" );

		// It resets again at once (R is still on), but the owner's compile rate is spent this second.
		CircuitSystem.Step( 0.02f );
		CircuitSystem.Step( 0.02f );
		check.True( CircuitChipSystem.Machine( chip ) == second, "a second reset in the same second waits" );
		check.True( state.Resets.Contains( chip ), "and stays asked for" );

		CircuitChipSystem.Restart( chip );
		check.Equal( 0.0, CircuitChipSystem.Machine( chip ).Runtime.Quota.OpsDebt, "the tool's reset starts the quota clean" );
		chip.GameObject.Destroy();
		policy.Reset();
		CircuitLimits.Reset();
		CircuitSystem.Prune();
	}

	// The same bundle compiles once; the cache holds at most CompileCacheEntries.
	static void Cache( CircuitCheck check )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		CircuitChipSystem.ClearCache();
		var a = new CircuitChipBundle { Source = "@persist N\nN = 1" };
		var b = new CircuitChipBundle { Source = "@persist N\nN = 2" };

		var compiles = state.Compiles;
		var watch = System.Diagnostics.Stopwatch.StartNew();
		var one = CircuitChipSystem.Compile( a );
		var compileMs = watch.Elapsed.TotalMilliseconds;
		watch = System.Diagnostics.Stopwatch.StartNew();
		var two = CircuitChipSystem.Compile( new CircuitChipBundle { Source = "@persist N\nN = 1" } );
		var hitMs = watch.Elapsed.TotalMilliseconds;
		check.True( one == two, "the same source gives the cached program" );
		check.Equal( compiles + 1, state.Compiles, "and compiles once" );
		check.True( hitMs <= compileMs + 0.5, $"a cache hit ({hitMs:0.000} ms) costs no more than a compile ({compileMs:0.000} ms)" );

		var withInclude = new CircuitChipBundle { Source = "#include \"lib\"\n@persist N\nN = f()" };
		withInclude.Includes["lib"] = "function number f() { return 1 }";
		var other = new CircuitChipBundle { Source = "#include \"lib\"\n@persist N\nN = f()" };
		other.Includes["lib"] = "function number f() { return 2 }";
		check.True( CircuitChipSystem.Compile( withInclude ) != CircuitChipSystem.Compile( other ), "a different include is a different program" );

		policy.CompileCacheEntries = 1;
		CircuitChipSystem.ClearCache();
		compiles = state.Compiles;
		CircuitChipSystem.Compile( a );
		CircuitChipSystem.Compile( b );
		CircuitChipSystem.Compile( a );
		check.Equal( compiles + 3, state.Compiles, "past CompileCacheEntries the oldest is forgotten" );
		check.True( state.Cache.Count <= 1, "the cache stays within CompileCacheEntries" );

		CircuitChipSystem.Compile( new CircuitChipBundle { Source = "this is not a program (" } );
		check.True( state.Cache.Count <= 1, "a failed compile isn't cached" );
		policy.Reset();
		CircuitChipSystem.ClearCache();
	}

	// Hologram counts are kept as holograms come and go, and the server has a cap.
	static void Holograms( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		var total = state.HologramsTotal;
		var mine = CircuitChipSystem.HologramsOf( Connection.Local );

		policy.MaxHologramsTotal = total + 2;
		var chip = rig.Chip( "@persist Can Left\nholoCreate(1)\nholoCreate(2)\nCan = holoCanCreate()\nLeft = holoRemainingSpawns()\nholoCreate(3)", new Vector3( 0, 0, 1300 ) );
		check.Equal( total + 2, state.HologramsTotal, "the server's count follows created holograms" );
		check.Equal( mine + 2, CircuitChipSystem.HologramsOf( Connection.Local ), "and the owner's" );
		check.Equal( 0.0, CircuitChipTestRig.Number( chip, "Can" ), "at MaxHologramsTotal no chip may create more" );
		check.Equal( 0.0, CircuitChipTestRig.Number( chip, "Left" ), "and none remain" );
		check.Equal( 2, CircuitChipTestRig.Runtime( chip ).Holograms.Count, "the third is refused" );

		CircuitChipTestRig.Runtime( chip ).Holograms.Delete( 1 );
		check.Equal( total + 1, state.HologramsTotal, "deleting one counts down" );
		var other = CircuitChipTestRig.Runtime( chip ).Holograms.Get( 2 );
		other.DestroyImmediate();
		CircuitChipTestRig.Runtime( chip ).Holograms.BeginTick();
		check.Equal( total, state.HologramsTotal, "one removed by something else is counted down at the next tick" );
		check.Equal( mine, CircuitChipSystem.HologramsOf( Connection.Local ), "the owner's too" );

		// The server's model loads per tick.
		policy.Reset();
		policy.HologramModelLoadsServerPerTick = 1;
		var loader = rig.Chip( "holoCreate(1)\nholoModel(1, \"models/dev/box.vmdl\")\nholoCreate(2)\nholoModel(2, \"models/citizen/citizen.vmdl\")", new Vector3( 40, 0, 1300 ) );
		check.Equal( 1, state.ModelLoadsTotal, "the server loads at most HologramModelLoadsServerPerTick models a tick" );
		var holograms = CircuitChipTestRig.Runtime( loader ).Holograms;
		check.True( holograms.Get( 2 )?.GetComponent<ModelRenderer>()?.Model == Model.Cube, "the refused one keeps its model" );

		chip.GameObject.Destroy();
		loader.GameObject.Destroy();
		CircuitSystem.Prune();
		policy.Reset();
	}

	// A chat line reaches the chips that listen, at most ChatRunsPerSpeakerPerSecond lines a second per speaker.
	static void Chat( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		state.ChatSpeakers.Clear();
		policy.OwnerTimePerTickMs = 0;
		policy.ServerTimePerTickMs = 0;
		var listener = rig.Chip( "@persist Heard\nif (first()) { runOnChat(1) }\nif (chatClk()) { Heard++ }", new Vector3( 0, 0, 1400 ) );
		var deaf = rig.Chip( "@persist N\nN = 1", new Vector3( 40, 0, 1400 ) );
		check.True( CircuitChipSystem.Machine( listener ).HearsChat && !CircuitChipSystem.Machine( deaf ).HearsChat, "only chips with runOnChat or a chat event hear chat" );

		for ( var i = 0; i < 10; i++ ) CircuitChipSystem.ChatAll( Connection.Local, "line " + i );
		check.Equal( (double)policy.ChatRunsPerSpeakerPerSecond, CircuitChipTestRig.Number( listener, "Heard" ), "a speaker's lines reach chips at most ChatRunsPerSpeakerPerSecond a second" );
		check.True( !CircuitChipSystem.ChatAll( null, "nobody" ), "a line from nobody reaches nothing" );

		listener.GameObject.Destroy();
		deaf.GameObject.Destroy();
		state.ChatSpeakers.Clear();
		CircuitSystem.Prune();
	}

	// Chip sounds share the owner's sound window with sound emitters.
	static void Sounds( CircuitCheck check, CircuitChipTestRig rig )
	{
		var limits = CircuitHost.Limits();
		CircuitLimits.Reset();
		limits.SoundsPerPlayerPerSecond = 1;
		check.Equal( 1.0, rig.Num( "soundPlay(\"a.sound\") + soundPlay(\"a.sound\")" ), "a chip plays within its owner's SoundsPerPlayerPerSecond" );
		limits.Reset();
		CircuitLimits.Reset();
	}

	// Finds count as physics queries, and keep only the nearest MaxFindResults.
	static void Finds( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var limits = CircuitHost.Limits();
		limits.PhysicsQueriesPerOwnerPerTick = 1;
		check.Equal( 10.0, rig.NumOf( "A = findCanQuery()\nfindInSphere(entity():pos(), 10)\nB = findCanQuery()\nR = A * 10 + B" ), "after the owner's one query this tick, findCanQuery() reads 0" );
		limits.Reset();

		policy.MaxFindResults = 2;
		var chip = rig.Chip( "@persist N", new Vector3( 0, 0, 1500 ) );
		var runtime = CircuitChipTestRig.Runtime( chip );
		var objects = new List<GameObject>();
		for ( var i = 0; i < 40; i++ ) objects.Add( rig.Circuit.Object( "circuit_test_find", new Vector3( 1000 + (i * 37 % 40) * 10, 0, 1500 ) ) );
		var ops = runtime.Quota.TickOps;
		var found = CircuitChipFindLib.Collect( runtime, objects, new Vector3( 1000, 0, 1500 ) );
		check.Equal( 2, found.Count, "only the nearest MaxFindResults are kept" );
		check.True( found.Count == 2 && (GameObject)found.Items[0] == objects.OrderBy( x => x.WorldPosition.x ).First() && (GameObject)found.Items[1] == objects.OrderBy( x => x.WorldPosition.x ).Skip( 1 ).First(), "nearest first" );
		check.Equal( 3 + 2, runtime.Quota.TickOps - ops, "a find costs an op per 16 hits (40 hits: 3) plus one per result" );
		chip.GameObject.Destroy();
		policy.Reset();
		CircuitSystem.Prune();
	}
}
