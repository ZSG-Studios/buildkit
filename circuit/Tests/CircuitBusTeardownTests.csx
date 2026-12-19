/// <summary>
/// Tearing down a wireless channel costs O(members): when every member of a 64-member channel
/// leaves at once, each slot a leaver sent is reset once, at the next step, to whoever remains (here
/// nobody), instead of every leave broadcasting to every remaining member. Leaving finds its slots
/// through the reverse index, and the wait queue drops stale entries lazily, so a component that
/// retuned while waiting is admitted once, and the next waiting one gets the other free place.
/// </summary>
public static class CircuitBusTeardownTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			CircuitPolicy.Current().Reset();
			Stage( check, "Teardown", () => Teardown( check, rig ) );
			Stage( check, "Waiting", () => Waiting( check, rig ) );
		}
		finally
		{
			CircuitPolicy.Current().Reset();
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

	static void Teardown( CircuitCheck check, CircuitTestRig rig )
	{
		var bus = CircuitBus.State();
		var holder = rig.Object( "circuit_test_bus_holder", new Vector3( 0, 0, 4600 ) );
		var radios = new List<CircuitWirelessRadio>();
		for ( var i = 0; i < 64; i++ )
		{
			var go = new GameObject( holder, true, "circuit_test_bus_radio" );
			go.LocalPosition = new Vector3( (i % 8) * 20, (i / 8) * 20, 0 );
			var radio = (CircuitWirelessRadio)CircuitCatalog.Find( "comms.radio" ).Create( go );
			radio.CatalogId = "comms.radio";
			radio.Channel = 4242;
			radio.Tune();
			radios.Add( radio );
		}

		var name = radios[0].Joined;
		check.True( name is not null && radios.All( x => x.Joined == name ), "the 64 radios share one channel" );
		check.Equal( 64, bus.Members.TryGetValue( name, out var members ) ? members.Count : -1, "all members" );

		// Every member sends its own slot, so each one holds a slot when it leaves.
		for ( var i = 0; i < radios.Count; i++ ) CircuitBus.Send( radios[i], name, "S" + i, CircuitValue.Of( 1.0 ) );
		check.True( radios.All( x => bus.HeldSlots.TryGetValue( x, out var held ) && held.Count == 1 ), "each sender holds its slot in the reverse index" );

		var before = bus.Deliveries;
		var started = CircuitClock.Now();
		holder.Enabled = false;
		CircuitBus.Step();
		var took = CircuitClock.Now() - started;
		var deliveries = bus.Deliveries - before;
		check.True( deliveries <= 64, $"the channel emptying costs O(64) deliveries ({deliveries}; every leave broadcasting to the rest was 2016)" );
		Log.Info( $"circuit: a 64-member channel emptying at once made {deliveries} deliveries in {took:0.00} ms" );

		check.True( !bus.Members.ContainsKey( name ) && !bus.Latest.ContainsKey( name ) && !bus.Senders.ContainsKey( name ), "the empty channel is forgotten" );
		check.True( radios.All( x => !bus.HeldSlots.ContainsKey( x ) && !bus.ChannelOf.ContainsKey( x ) ), "no leaver is remembered" );
		check.Equal( 0, bus.ResetDue.Count, "no reset is left due" );

		holder.DestroyImmediate();
		CircuitSystem.Prune();
	}

	// MaxMembersPerChannel 2: r3 waits, retunes away and back (leaving a stale entry), r4 waits too.
	// As the two members leave, r3 is admitted once and r4 takes the other place.
	static void Waiting( CircuitCheck check, CircuitTestRig rig )
	{
		var bus = CircuitBus.State();
		CircuitPolicy.Current().MaxMembersPerChannel = 2;
		var radios = new List<CircuitWirelessRadio>();
		for ( var i = 0; i < 4; i++ )
		{
			var radio = (CircuitWirelessRadio)rig.Spawn( "comms.radio", new Vector3( i * 30, 100, 4600 ) );
			radio.Channel = 4343;
			radio.Tune();
			radios.Add( radio );
		}

		var name = radios[0].Joined;
		check.True( CircuitBus.IsWaiting( radios[2] ) && CircuitBus.IsWaiting( radios[3] ), "the third and fourth wait" );

		radios[2].Channel = 4344;
		radios[2].Tune();
		check.True( !CircuitBus.IsWaiting( radios[2] ), "retuned away, the third no longer waits" );
		radios[2].Channel = 4343;
		radios[2].Tune();
		check.True( CircuitBus.IsWaiting( radios[2] ), "and back, it waits again" );
		check.Equal( 2, bus.WaitingCount.TryGetValue( name, out var waiting ) ? waiting : -1, "two really wait, whatever the queue holds" );

		radios[0].GameObject.Enabled = false;
		check.True( radios[2].Joined == name && !CircuitBus.IsWaiting( radios[2] ), "a place frees: the third joins (at its first place in the queue)" );
		radios[1].GameObject.Enabled = false;
		check.True( radios[3].Joined == name, "the next place goes to the fourth, not to the third's stale entry" );
		check.Equal( 2, bus.Members.TryGetValue( name, out var members ) ? members.Count : -1, "the channel holds two" );
		check.True( !bus.Waiting.ContainsKey( name ) && !bus.WaitingCount.ContainsKey( name ), "nobody waits, so the queue is gone" );

		foreach ( var radio in radios ) radio.GameObject.Destroy();
		CircuitSystem.Prune();
		CircuitBus.Step();
		check.True( !bus.Members.ContainsKey( name ) && bus.Waiting.Count == 0 && bus.ResetDue.Count == 0, "an empty channel is forgotten" );
	}
}
