/// <summary>
/// The Remote Notifier: a placed button wired into a placed notifier shows its owner a notice,
/// within the rate limits. Who else receives it and how often are checked with stand-in players,
/// since a solo session has only one.
/// </summary>
public static class CircuitNotifierTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			CircuitNotifier.ResetRates();
			CircuitLimits.Reset();
			Signal( check, rig );
			Audience( check );
			Rates( check );
		}
		finally
		{
			CircuitNotifier.ResetRates();
			CircuitLimits.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	static void Signal( CircuitCheck check, CircuitTestRig rig )
	{
		var pawn = CircuitChipSystem.PlayerObject( Connection.Local );
		if ( !pawn.IsValid() )
		{
			check.True( false, "a local player is needed to place and press" );
			return;
		}

		var button = Place( check, rig, "input.button", pawn.WorldPosition + new Vector3( 50, -20, 40 ) ) as CircuitButton;
		var notifier = Place( check, rig, "comms.notifier", pawn.WorldPosition + new Vector3( 50, 20, 40 ) ) as CircuitNotifier;
		if ( button is null || notifier is null ) return;

		check.True( rig.Wire( button, "Out", notifier, "Send" ) is null, "a button wires into Send" );
		rig.Run( 2, 0.02f );
		check.Equal( 0, notifier.Sent, "nothing is sent before the signal" );

		Press( rig, button, true );
		check.Equal( 1, notifier.Sent, "pressing the button sends one notice" );
		check.Equal( "Signal received", notifier.LastShown, "the owner sees the notice text" );
		rig.Run( 5, 0.02f );
		check.Equal( 1, notifier.Sent, "a held signal sends once" );
		Press( rig, button, false );

		notifier.Message = "  Door\nopened  ";
		Press( rig, button, true );
		check.Equal( 1, notifier.Sent, "a second notice at once is refused" );
		check.Equal( 1, notifier.Dropped, "and counted as dropped" );
		Press( rig, button, false );

		CircuitNotifier.ResetRates();
		Press( rig, button, true );
		check.Equal( 2, notifier.Sent, "it sends again once the rate allows" );
		check.Equal( "Door opened", notifier.LastShown, "with its own one-line text" );
		Press( rig, button, false );

		check.True( !notifier.Subscribe( Connection.Local ), "a device that isn't shared takes no subscribers" );
		notifier.Others = true;
		check.True( !notifier.Subscribe( Connection.Local ), "the owner has nothing to subscribe to" );
		check.True( !notifier.Subscribe( null ), "no caller, no subscription" );
	}

	static void Press( CircuitTestRig rig, CircuitButton button, bool down )
	{
		button.PressFrom( Connection.Local, down );
		rig.Run( 2, 0.02f );
	}

	// The host spawner, then the owner the spawn tool gives it.
	static CircuitComponent Place( CircuitCheck check, CircuitTestRig rig, string entry, Vector3 position )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = entry, Surface = new Transform( position, Rotation.LookAt( Vector3.Backward ) )
		} );
		check.True( result.Ok, $"{entry} places: {result.Reason}" );
		if ( !result.Ok ) return null;

		var go = rig.Keep( result.Object );
		Ownable.Set( go, Connection.Local );
		go.Enabled = true;
		return go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
	}

	static void Audience( CircuitCheck check )
	{
		var owner = Guid.NewGuid();
		var guest = Guid.NewGuid();
		var subscribers = new HashSet<Guid>();
		check.True( CircuitNotifierBudget.Gets( owner, owner, false, subscribers ), "the owner is notified by default" );
		check.True( !CircuitNotifierBudget.Gets( guest, owner, true, subscribers ), "a shared device sends nothing to a player who didn't ask" );
		subscribers.Add( guest );
		check.True( CircuitNotifierBudget.Gets( guest, owner, true, subscribers ), "a subscriber of a shared device is notified" );
		check.True( !CircuitNotifierBudget.Gets( guest, owner, false, subscribers ), "sharing off stops subscribers" );
		check.True( !CircuitNotifierBudget.Gets( Guid.Empty, Guid.Empty, true, subscribers ), "nobody owns, nobody hears" );
	}

	static void Rates( CircuitCheck check )
	{
		var budget = new CircuitNotifierBudget();
		var owner = Guid.NewGuid();
		var device = Guid.NewGuid();
		check.True( budget.Send( device, owner, 100 ), "first send" );
		check.True( !budget.Send( device, owner, 101.9 ), "one device waits its interval" );
		check.True( budget.Send( device, owner, 102 ), "then sends" );
		for ( var i = 2; i < CircuitNotifierBudget.OwnerCount; i++ )
			check.True( budget.Send( Guid.NewGuid(), owner, 103 ), "the owner's other devices share the allowance" );
		check.True( !budget.Send( Guid.NewGuid(), owner, 104 ), "which runs out" );
		check.True( budget.Send( Guid.NewGuid(), Guid.NewGuid(), 104 ), "without holding back anyone else" );
		check.True( budget.Send( Guid.NewGuid(), owner, 110 ), "and returns" );

		var player = Guid.NewGuid();
		for ( var i = 0; i < CircuitNotifierBudget.RecipientCount; i++ )
			check.True( budget.Receive( player, 200 ), "a player takes a few notices from others" );
		check.True( !budget.Receive( player, 209 ), "then no more" );
		check.True( budget.Receive( player, 210 ), "until the window passes" );
		check.True( budget.Send( device, owner, 1 ), "a clock that went back starts afresh" );
	}
}
