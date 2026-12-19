/// <summary>
/// The host's server-wide bounds for busy and hostile builds: components that arrive past a
/// component cap (a paste, a dupe, an owner given afterwards) stay inert until there is room; gate
/// evaluation stops at the per-owner and server time budgets, not just at counts; emptied
/// per-owner queues are dropped; a wireless channel holds at most MaxMembersPerChannel members.
/// </summary>
public static class CircuitBudgetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		try
		{
			policy.Reset();
			Stage( check, "Inert", () => Inert( check, rig ) );
			Stage( check, "LateOwner", () => LateOwner( check, rig ) );
			Stage( check, "ServerCap", () => ServerCap( check, rig ) );
			Stage( check, "WorkTime", () => WorkTime( check, rig ) );
			Stage( check, "Queues", () => Queues( check, rig ) );
			Stage( check, "Channel", () => Channel( check, rig ) );
		}
		finally
		{
			policy.Reset();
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
			CircuitPolicy.Current().Reset();
		}
	}

	// A component made the way a paste makes one: its owner set before it is enabled.
	static CircuitComponent Owned( CircuitTestRig rig, string id, Vector3 at )
	{
		var go = new GameObject( false, "circuit_test_" + id );
		go.WorldPosition = at;
		rig.Keep( go );
		Ownable.Set( go, Connection.Local );
		var component = CircuitCatalog.Find( id ).Create( go );
		component.CatalogId = id;
		go.Enabled = true;
		return component;
	}

	// Past MaxComponentsPerPlayer a component that arrives any way but the tools stays inert: no
	// evaluation, no think, not counted. Once the owner has room it starts working.
	static void Inert( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var me = Connection.Local.Id;
		var owned = CircuitSystem.OwnedBy( me );
		policy.MaxComponentsPerPlayer = owned + 2;

		var gates = new List<CircuitComponent>();
		for ( var i = 0; i < 4; i++ ) gates.Add( Owned( rig, "gate.not", new Vector3( i * 30, 0, 2000 ) ) );
		var timer = Owned( rig, "gate.timer", new Vector3( 150, 0, 2000 ) );

		check.Equal( owned + 2, CircuitSystem.OwnedBy( me ), "only components up to the cap are counted" );
		check.Equal( 2, gates.Count( x => CircuitSystem.IsInert( x ) ), "the ones past it are inert" );
		check.True( CircuitTestRig.Bool( gates[0] ) && CircuitTestRig.Bool( gates[1] ), "the first ones evaluated (NOT of off is on)" );
		check.True( !CircuitTestRig.Bool( gates[2] ) && !CircuitTestRig.Bool( gates[3] ), "the inert ones never evaluated" );
		check.True( CircuitSystem.IsInert( timer ) && !state.Thinkers.Contains( timer ), "an inert time gate doesn't think" );
		check.True( !state.Entries.ContainsKey( gates[3] ) && !state.Live.Contains( gates[3] ), "nor is it live" );

		rig.Feed( gates[3], "A", true );
		check.True( !CircuitTestRig.Bool( gates[3] ) && state.Inert.Contains( gates[3] ), "an input change doesn't evaluate it" );

		policy.MaxComponentsPerPlayer = 0;
		rig.Run( 2, 0.02f );
		check.True( gates.All( x => !CircuitSystem.IsInert( x ) ) && !CircuitSystem.IsInert( timer ), "with room again they come alive" );
		check.True( CircuitTestRig.Bool( gates[2] ), "with their current inputs" );
		check.True( state.Thinkers.Contains( timer ), "the time gate thinks again" );
		check.Equal( owned + 5, CircuitSystem.OwnedBy( me ), "and they count" );

		foreach ( var gate in gates ) gate.GameObject.Destroy();
		timer.GameObject.Destroy();
		CircuitSystem.Prune();
		check.Equal( 0, state.Inert.Count, "nothing stays held" );
	}

	// A component that came alive ownerless and is given to a player at the cap afterwards (a
	// paste sets the owner just after enabling) is held inert within a tick.
	static void LateOwner( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var me = Connection.Local.Id;
		var owned = CircuitSystem.OwnedBy( me );
		policy.MaxComponentsPerPlayer = Math.Max( 1, owned );
		var filler = owned == 0 ? Owned( rig, "gate.not", new Vector3( 0, 60, 2000 ) ) : null;
		owned = CircuitSystem.OwnedBy( me );

		var late = rig.Spawn( "gate.not", new Vector3( 30, 60, 2000 ) );
		check.True( !CircuitSystem.IsInert( late ), "ownerless, it runs at first" );
		Ownable.Set( late.GameObject, Connection.Local );
		CircuitSystem.Step( 0.02f );
		check.True( CircuitSystem.IsInert( late ), "given to a player at the cap, it is held within a tick" );
		check.Equal( owned, CircuitSystem.OwnedBy( me ), "and isn't counted" );

		late.GameObject.Destroy();
		filler?.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// Past MaxComponentsTotal, any newcomer is held, owned or not.
	static void ServerCap( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		var filler = rig.Spawn( "gate.not", new Vector3( 0, 90, 2000 ) );
		policy.MaxComponentsTotal = state.Live.Count;
		var extra = rig.Spawn( "gate.not", new Vector3( 0, 120, 2000 ) );
		check.True( CircuitSystem.IsInert( extra ), "at MaxComponentsTotal a newcomer is inert" );
		check.True( !CircuitTestRig.Bool( extra ), "and doesn't evaluate" );

		policy.MaxComponentsTotal = 0;
		CircuitSystem.Step( 0.02f );
		check.True( !CircuitSystem.IsInert( extra ) && CircuitTestRig.Bool( extra ), "with room it runs" );
		extra.GameObject.Destroy();
		filler.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// Gate evaluation stops at the time budgets: an owner past MaxWorkMsPerOwnerPerTick waits for
	// next tick, and every owner waits once the server's MaxWorkMsPerTick is spent.
	static void WorkTime( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var state = CircuitSystem.State();
		check.True( policy.MaxWorkPerTick > 0 && policy.MaxWorkPerTick <= 5000, $"the server's evaluation count per tick is bounded ({policy.MaxWorkPerTick})" );
		check.True( policy.MaxWorkMsPerTick > 0 && policy.MaxWorkMsPerOwnerPerTick > 0, "and so is their time, by default" );

		var mine = new List<CircuitComponent>();
		var theirs = new List<CircuitComponent>();
		for ( var i = 0; i < 6; i++ )
		{
			mine.Add( Owned( rig, "gate.add", new Vector3( i * 30, 200, 2000 ) ) );
			theirs.Add( rig.Spawn( "gate.add", new Vector3( i * 30, 240, 2000 ) ) );
		}

		rig.Run( 2, 0.02f );
		CircuitSystem.Step( 0.02f );
		policy.MaxWorkMsPerOwnerPerTick = 0.000001f;
		var before = state.Work;
		foreach ( var gate in mine.Concat( theirs ) )
		{
			if ( gate.Accept( "A", CircuitValue.Of( 7.0 ) ) ) CircuitSystem.MarkDirty( gate );
		}

		CircuitSystem.Flush();
		check.Equal( 1, mine.Count( x => CircuitTestRig.Number( x ) == 7 ), "past its owner's time, an owner's other gates wait" );
		check.True( theirs.Count( x => CircuitTestRig.Number( x ) == 7 ) <= 1, "for every owner" );
		check.True( state.Work - before <= 2, $"so this tick ran at most one evaluation per owner ({state.Work - before})" );
		check.True( state.WorkMsByOwner.TryGetValue( Connection.Local.Id, out var spent ) && spent > 0, "the owner's evaluation time is kept" );

		policy.MaxWorkMsPerOwnerPerTick = new CircuitPolicySettings().MaxWorkMsPerOwnerPerTick;
		rig.Run( 2, 0.02f );
		check.True( mine.Concat( theirs ).All( x => CircuitTestRig.Number( x ) == 7 ), "the rest evaluate on later ticks" );

		CircuitSystem.Step( 0.02f );
		policy.MaxWorkMsPerTick = 0.000001f;
		before = state.Work;
		foreach ( var gate in mine.Concat( theirs ) )
		{
			if ( gate.Accept( "A", CircuitValue.Of( 9.0 ) ) ) CircuitSystem.MarkDirty( gate );
		}

		CircuitSystem.Flush();
		check.True( state.Work - before <= 1, $"past the server's time, nobody's gates evaluate this tick ({state.Work - before})" );
		check.True( state.WorkMs > 0, "the tick's evaluation time is kept" );
		policy.MaxWorkMsPerTick = new CircuitPolicySettings().MaxWorkMsPerTick;
		rig.Run( 2, 0.02f );
		check.True( mine.Concat( theirs ).All( x => CircuitTestRig.Number( x ) == 9 ), "and all of them later" );

		foreach ( var gate in mine.Concat( theirs ) ) gate.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// An owner's queue is dropped once it empties, so players who leave leave nothing behind.
	static void Queues( CircuitCheck check, CircuitTestRig rig )
	{
		var state = CircuitSystem.State();
		var gate = Owned( rig, "gate.add", new Vector3( 0, 300, 2000 ) );
		rig.Feed( gate, "A", 3.0 );
		check.Equal( 3.0, CircuitTestRig.Number( gate ), "the gate evaluated" );
		check.True( !state.Queues.ContainsKey( Connection.Local.Id ), "its owner's emptied queue is dropped" );
		check.Equal( 0, state.Queues.Count, "no empty queue is kept" );
		gate.GameObject.Destroy();
		CircuitSystem.Prune();
	}

	// A channel holds at most MaxMembersPerChannel; one past it is silent until a member leaves.
	static void Channel( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		policy.MaxMembersPerChannel = 2;
		var radios = new List<CircuitWirelessRadio>();
		for ( var i = 0; i < 3; i++ )
		{
			var radio = (CircuitWirelessRadio)rig.Spawn( "comms.radio", new Vector3( i * 30, 400, 2000 ) );
			radio.Channel = 4321;
			radio.Tune();
			radios.Add( radio );
		}

		var name = radios[0].Joined;
		check.True( !CircuitBus.IsWaiting( radios[0] ) && !CircuitBus.IsWaiting( radios[1] ), "the first two join" );
		check.True( CircuitBus.IsWaiting( radios[2] ), "the third waits" );
		check.Equal( 2, CircuitBus.State().Members.TryGetValue( name, out var members ) ? members.Count : -1, "the channel holds two" );

		rig.Feed( radios[0], "A", 5.0 );
		check.Equal( 5.0, CircuitTestRig.Number( radios[1], "OutA" ), "a member hears" );
		check.Equal( 0.0, CircuitTestRig.Number( radios[2], "OutA" ), "the waiting one doesn't" );

		radios[1].GameObject.Enabled = false;
		check.True( !CircuitBus.IsWaiting( radios[2] ), "when a member leaves, the waiting one joins" );
		check.Equal( 5.0, CircuitTestRig.Number( radios[2], "OutA" ), "and hears the channel's latest values" );

		foreach ( var radio in radios ) radio.GameObject.Destroy();
		CircuitSystem.Prune();
		check.True( !CircuitBus.State().Members.ContainsKey( name ) && CircuitBus.State().Waiting.Count == 0, "an empty channel is forgotten" );
	}
}
