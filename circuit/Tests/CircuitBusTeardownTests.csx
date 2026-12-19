/// <summary>
/// Tearing down a wireless channel costs O(members): when every member of a 64-member channel
/// leaves at once, each slot a leaver sent is reset once, at the next step, to whoever remains (here
/// nobody), instead of every leave broadcasting to every remaining member. Leaving finds its slots
/// through the reverse index, and the wait queue drops stale entries lazily, so a component that
/// retuned while waiting is admitted once, and the next waiting one gets the other free place. The
/// per-channel due-reset sets are pooled: a leave rents one, the step's ResetDue.Clear hands every
/// set back, and a rented set is never in the pool while it is live (so no set is handed out or
/// returned twice).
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
			Stage( check, "DuePool", () => DuePool( check, rig ) );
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

	// Two channels, each losing one member (its set stays due) and later the rest: the step's
	// ResetDue.Clear returns every set to the SpareDue pool, a live set is never in the pool, and a
	// later leave rents a pooled set again rather than allocating.
	static void DuePool( CircuitCheck check, CircuitTestRig rig )
	{
		var bus = CircuitBus.State();
		// Empty the pool, so the counts below are exact whatever earlier tests left in it.
		while ( bus.SpareDue.Count > 0 ) bus.SpareDue.Pop();

		var radios = new List<CircuitWirelessRadio>();
		for ( var i = 0; i < 5; i++ )
		{
			var radio = (CircuitWirelessRadio)rig.Spawn( "comms.radio", new Vector3( (i % 2) * 30, 160 + (i / 2) * 30, 4600 ) );
			radio.Channel = i == 4 ? 4444 : 4444 + (i / 2);
			radio.Tune();
			radios.Add( radio );
		}

		var nameA = radios[1].Joined;
		var nameB = radios[3].Joined;
		for ( var i = 0; i < radios.Count; i++ ) CircuitBus.Send( radios[i], radios[i].Joined, "S" + i, CircuitValue.Of( 1.0 ) );

		// One leaver per channel: each channel keeps a member, so its due set stays live.
		radios[0].GameObject.Enabled = false;
		radios[2].GameObject.Enabled = false;
		check.True( bus.ResetDue.TryGetValue( nameA, out var dueA ) && dueA.Count == 1, "channel A holds its leaver's slot" );
		check.True( bus.ResetDue.TryGetValue( nameB, out var dueB ) && dueB.Count == 1, "and channel B its own" );
		check.True( dueA != dueB, "the two channels rent separate sets" );
		check.Equal( 0, bus.SpareDue.Count, "renting took nothing and returned nothing" );

		CircuitBus.Step();
		check.Equal( 0, bus.ResetDue.Count, "the step cleared ResetDue" );
		check.True( Pooled( bus, dueA ) && Pooled( bus, dueB ), "and Clear returned every set to the pool" );
		check.Equal( 2, bus.SpareDue.Count, "the pool holds exactly the two sets" );
		check.True( NoDuplicates( bus ), "no set is pooled twice" );

		// Channel A loses another member while two remain: the rented set is live again, it is one of
		// the two just returned (not a fresh allocation) and it isn't in the pool while it is live.
		radios[4].GameObject.Enabled = false;
		check.True( bus.ResetDue.TryGetValue( nameA, out var rented ) && (rented == dueA || rented == dueB), "a later leave rents one of the pooled sets" );
		check.True( !Pooled( bus, rented ), "and it isn't in the pool while it is live" );
		check.Equal( 1, bus.SpareDue.Count, "so the pool holds only the other set" );

		// The last leavers: the forget path rents and returns at once, so the pool ends as it was.
		radios[3].GameObject.Enabled = false;
		radios[1].GameObject.Enabled = false;
		check.True( !bus.Members.ContainsKey( nameA ) && !bus.Members.ContainsKey( nameB ), "both emptied channels are forgotten" );
		check.Equal( 0, bus.ResetDue.Count, "with nothing left due" );
		check.Equal( 2, bus.SpareDue.Count, "and the pool holds exactly the two sets again" );
		check.True( NoDuplicates( bus ), "still without a set pooled twice" );

		foreach ( var radio in radios ) radio.GameObject.Destroy();
		CircuitSystem.Prune();
		CircuitBus.Step();
		check.True( bus.ResetDue.Count == 0 && bus.SpareDue.Count == 2, "and it stays that way" );
	}

	// Whether the pool holds this exact set (pops the pool and puts it back in order).
	static bool Pooled( CircuitBusState bus, HashSet<string> set )
	{
		var all = new List<HashSet<string>>();
		while ( bus.SpareDue.Count > 0 ) all.Add( bus.SpareDue.Pop() );
		var found = all.Contains( set );
		for ( var i = all.Count - 1; i >= 0; i-- ) bus.SpareDue.Push( all[i] );
		return found;
	}

	// Whether no set sits in the pool twice (pops the pool and puts it back in order).
	static bool NoDuplicates( CircuitBusState bus )
	{
		var all = new List<HashSet<string>>();
		while ( bus.SpareDue.Count > 0 ) all.Add( bus.SpareDue.Pop() );
		var clean = true;
		for ( var i = 0; i < all.Count && clean; i++ )
		{
			for ( var j = i + 1; j < all.Count; j++ )
			{
				if ( all[i] == all[j] ) clean = false;
			}
		}

		for ( var i = all.Count - 1; i >= 0; i-- ) bus.SpareDue.Push( all[i] );
		return clean;
	}
}
