/// <summary>Held controls, immediate seat exchanges and local-only keypad entries.</summary>
public static class CircuitControlLifecycleTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var hooks = CircuitHost.Hooks();
		var stand = new CircuitHostStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			var button = (CircuitButton)rig.Spawn( "input.button" );
			button.OffValue = -7;
			button.OnValue = 4;
			var sink = rig.Spawn( "gate.add" );
			check.True( rig.Wire( button, "Out", sink, "A" ) is null, "button wired" );
			stand.PressRule = ( part, caller ) => true;
			button.PressFrom( Connection.Local, true );
			check.True( button.IsOn, "accepted hold" );
			stand.PressRule = ( part, caller ) => false;
			button.PressFrom( Connection.Local, false );
			check.True( !button.IsOn, "can release existing hold after leaving reach" );
			button.PressFrom( Connection.Local, true );
			check.True( !button.IsOn, "cannot start hold out of reach" );
			stand.PressRule = null;
			button.Push( true );
			button.Toggle = true;
			rig.Run( 1, 0.02f );
			check.Equal( -7.0, CircuitTestRig.Number( button ), "held to toggle returns configured off" );
			button.Push( true );
			button.Push( false );
			check.True( button.IsOn, "latched" );
			button.Toggle = false;
			rig.Run( 1, 0.02f );
			check.True( sink.IsWired( "A" ) && CircuitTestRig.Number( button ) == -7, "latched to hold preserves wire" );

			var key = (CircuitNumpadInput)rig.Spawn( "input.numpad" );
			check.True( rig.Wire( key, "Out", sink, "B" ) is null, "listener wired" );
			key.PressKey( true );
			key.Toggle = true;
			key.PressKey( true );
			check.True( !key.IsOn, "held key must be released after toggle change" );
			key.PressKey( false );
			key.PressKey( true );
			key.PressKey( false );
			check.True( key.IsOn, "listener latched" );
			key.Toggle = false;
			rig.Run( 1, 0.02f );
			check.True( sink.IsWired( "B" ) && CircuitTestRig.Number( key ) == 0, "listener returns zero with wire intact" );
			var channel = key.Joined;
			key.Hear( channel, CircuitNumpadOutput.Slot, CircuitValue.Of( true ) );
			check.True( key.IsOn, "heard current sender" );
			key.Pad = 5;
			key.Hear( channel, CircuitNumpadOutput.Slot, CircuitValue.Of( true ) );
			check.True( !key.IsOn, "retune forgets old sender and ignores stale delivery" );

			var pod = (CircuitPodController)rig.Spawn( "input.pod" );
			var a = rig.Object( "first_driver" );
			var b = rig.Object( "second_driver" );
			pod.Drive( a, action => true, new Angles( 30, 15, 0 ) );
			bool cleared = true;
			pod.Drive( b, action =>
			{
				if ( action == "Forward" )
				{
					cleared = pod.Output( "Driver" ).Entity is null && pod.Output( "Aim" ).Angle.yaw == 0;
					foreach ( var keyId in CircuitPodController.Keys )
						if ( CircuitTestRig.Bool( pod, keyId ) ) cleared = false;
				}
				return action == "Jump";
			}, Angles.Zero );
			check.True( cleared && pod.Output( "Driver" ).Entity == b && CircuitTestRig.Bool( pod, "Jump" ), "previous controls clear before new driver is sampled" );
			pod.Drive( null, null, Angles.Zero );
			check.True( !CircuitTestRig.Bool( pod, "Driving" ) && !CircuitTestRig.Bool( pod, "Jump" ), "seat exit" );

			var first = new CircuitKeypadInput();
			var second = new CircuitKeypadInput();
			for ( int i = 0; i < 4; i++ )
			{
				first.Tap( 1, false, i );
				second.Tap( 9, false, i );
			}
			check.Equal( 11111, first.Tap( 11, false, 4 ), "first local entry" );
			first.Feedback( 1, 4 );
			check.Equal( "****", second.Display( 4 ), "second mask unaffected" );
			check.Equal( 19999, second.Tap( 11, false, 4 ), "second independent entry" );
			first.Refresh( false, 4 );
			check.Equal( "ENTER PIN", first.Display( 4 ), "looking away clears private feedback" );
		}
		finally
		{
			stand.PressRule = null;
			hooks.Host = stand.Next;
			rig.Dispose();
		}
		return check.Result();
	}
}
