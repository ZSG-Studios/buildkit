/// <summary>Exercise only fresh test pads. Restore the host press guard even on a failed check.</summary>
public static class CircuitKeypadTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		PhysicalKeys( check );
		var user = Connection.Local;
		if ( user is null || !Networking.IsHost ) return "keypad tests require the disposable local host";
		var state = new CircuitKeypadSession( user.Id, 10007 );
		check.True( !CircuitKeypadSession.Valid( 1999 ) && !CircuitKeypadSession.Valid( 20999 ) &&
			!CircuitKeypadSession.Valid( 2000000 ) && CircuitKeypadSession.Valid( 1000000 ), "four to six digits only" );
		check.Equal( 0, state.Attempt( 0, 0 ), "malformed submission ignored" );
		check.Equal( -1, state.Attempt( 10008, 0 ), "wrong entry" );
		check.Equal( 0, state.Attempt( 10007, 0.5 ), "cooldown cannot be skipped" );
		check.Equal( -1, state.Attempt( 10008, 1 ), "second miss" );
		check.Equal( -1, state.Attempt( 10008, 2 ), "third miss" );
		check.Equal( 0, state.Attempt( 10007, 16.9 ), "locked pad stays silent" );
		check.Equal( 1, state.Attempt( 10007, 17 ), "leading zeros survive the lockout" );

		var rig = new CircuitTestRig();
		var hooks = CircuitHost.Hooks();
		var stand = new CircuitHostStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			var submit = CircuitKeypadHost.Hooks().Submit;
			if ( CircuitKeypadHost.Hooks().Host is null ) return "keypad host adapter missing";
			var go = rig.Object( "circuit_test_keypad" );
			var pad = go.AddComponent<CircuitKeypad>();
			var allow = true;
			stand.PressRule = ( CircuitComponent part, Connection caller ) => part == pad && caller == user && allow;
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 10007 } );
			Ownable.Set( go, user );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			Quiet( check, pad, "ownerless configuration refused" );
			allow = false;
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 10007 } );
			allow = true;
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			Quiet( check, pad, "press guard blocks configuration" );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, FromWorld = true, Action = CircuitKeypad.Configure, Entry = 10007 } );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			Quiet( check, pad, "world configuration requires an aimed physical pad even with a permissive press hook" );

			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 10007 } );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 2 } );
			allow = false;
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Reset, Entry = 0 } );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			Quiet( check, pad, "press guard blocks entry" );
			allow = true;
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			check.True( CircuitTestRig.Bool( pad, "Grant" ) && !CircuitTestRig.Bool( pad, "Deny" ), "grant alone" );
			check.Equal( "GRANTED", pad.DisplayText, "host acknowledges grant" );
			var screen = CheckFace( pad, check, "GRANTED", true, null );
			pad.RunThink( 0.25f );
			check.True( CircuitTestRig.Bool( pad, "Grant" ), "pulse still live" );
			pad.RunThink( 0.25f );
			Quiet( check, pad, "grant expires" );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 10007 } );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10008 } );
			check.True( !CircuitTestRig.Bool( pad, "Grant" ) && CircuitTestRig.Bool( pad, "Deny" ), "deny alone" );
			check.Equal( "DENIED", pad.DisplayText, "host acknowledges denial" );
			CheckFace( pad, check, "DENIED", false, screen );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Reset, Entry = 0 } );
			CheckFace( pad, check, "CLEARED", false, screen );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			Quiet( check, pad, "reset clears the pulse and code" );
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Configure, Entry = 10007 } );
			pad.Enabled = false;
			pad.Enabled = true;
			submit( new CircuitKeypadRequest { Pad = pad, Caller = user, Action = CircuitKeypad.Enter, Entry = 10007 } );
			Quiet( check, pad, "re-enabled keypad starts unconfigured" );
		}
		finally
		{
			stand.PressRule = null;
			hooks.Host = stand.Next;
			rig.Dispose();
		}
		return check.Result();
	}

	static TextRenderer CheckFace( CircuitKeypad pad, CircuitCheck check, string expected, bool first, TextRenderer screen )
	{
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) { check.True( false, "missing keypad test camera" ); return null; }
		var face = new Transform( camera.WorldPosition + camera.WorldRotation.Forward * 36f,
			Rotation.LookAt( -camera.WorldRotation.Forward ), new Vector3( 0.3f, 14, 20 ) );
		check.True( CircuitKeypadFace.IsDetailed( pad ) == !first, "expected face lifecycle for " + expected );
		if ( first )
		{
			CircuitKeypadFace.UpdateFace( pad, -1, pad.DisplayText, face );
			foreach ( var owner in scene.GetAllObjects( true ) )
			{
				if ( owner.Name != "circuit_keypad_face" || owner.IsDestroyed || !owner.Active ||
					owner.WorldPosition.Distance( face.Position ) > 0.01f ) continue;
				foreach ( var child in owner.Children )
				{
					var text = child.GetComponent<TextRenderer>( true );
					if ( text.IsValid() && text.TextScope.Text == expected ) screen = text;
				}
			}
			check.True( screen.IsValid() && !screen.Enabled && !screen.Active, "first update configures hidden " + expected );
		}
		// The second draw reveals an unchanged message. Later feedback gets only one draw.
		CircuitKeypadFace.UpdateFace( pad, -1, pad.DisplayText, face );
		var found = false;
		foreach ( var label in scene.GetAllComponents<TextRenderer>() )
			if ( label == screen && label.Active && label.GameObject.Root.Name == "circuit_keypad_face" && label.TextScope.Text == expected ) found = true;
		check.True( found, "world screen shows " + expected );
		return screen;
	}

	static void PhysicalKeys( CircuitCheck check )
	{
		var input = new CircuitKeypadInput();
		foreach ( var owner in new bool[] { true, false } )
		{
			check.Equal( 0, input.Tap( 11, owner, 0 ), "empty physical OK asks the host for access" );
			check.True( input.Mask == "" && input.Display( 0 ) == "ENTER PIN", "no digits or local grant on empty OK" );
			check.Equal( -1, input.Tap( 12, owner, 0 ), "empty SET never requests access" );
			check.Equal( -1, input.Tap( 10, owner, 0 ), "empty backspace never requests access" );
			check.Equal( -1, input.Tap( 0, owner, 0 ), "zero remains a local digit" );
			check.Equal( -1, input.Tap( 11, owner, 0 ), "partial zero entry never requests automatic access" );
			check.Equal( "*", input.Mask, "short entry remains masked" );
			check.Equal( -1, input.Tap( 10, owner, 0 ), "erase the only digit" );
			check.Equal( 0, input.Tap( 11, owner, 0 ), "empty OK after erasing all digits" );
		}
		check.Equal( -1, input.Tap( 13, true, 0 ), "arm reset" );
		check.Equal( -1, input.Tap( 11, true, 0 ), "OK cancels reset without requesting access" );
		check.Equal( "", input.Mask, "reset confirmation cleared" );
		input.Feedback( 1, 0 );
		check.Equal( "ENTER PIN", input.Display( 1.5 ), "result timeout" );
		input.Feedback( -1, 0 );
		input.Tap( 3, false, 0 );
		check.Equal( "*", input.Display( 0 ), "new entry takes priority" );
		input.Clear();
		check.Equal( -1, CircuitKeypad.ActionFor( 9 ), "digits never submit" );
		check.Equal( CircuitKeypad.Enter, CircuitKeypad.ActionFor( 11 ), "enter cap" );
		check.Equal( CircuitKeypad.Configure, CircuitKeypad.ActionFor( 12 ), "set cap" );
		check.Equal( CircuitKeypad.Reset, CircuitKeypad.ActionFor( 13 ), "reset cap" );
		for ( var i = 0; i < 3; i++ ) check.Equal( -1, input.Tap( 0, false, 0 ), "local digit" );
		check.Equal( -1, input.Tap( 11, false, 0 ), "short entry" );
		input.Tap( 7, false, 1 );
		check.Equal( "****", input.Mask, "masked entry" );
		check.Equal( -1, input.Tap( 12, false, 1 ), "only owner can set" );
		check.Equal( 10007, input.Tap( 11, false, 1 ), "leading zeroes" );
		check.Equal( "", input.Mask, "submission clears" );
		for ( var i = 1; i <= 7; i++ ) input.Tap( i, true, 2 );
		check.Equal( "******", input.Mask, "six digit cap" );
		input.Tap( 10, true, 3 );
		check.Equal( 112345, input.Tap( 12, true, 3 ), "backspace and set" );
		input.Tap( 1, false, 4 );
		input.Refresh( false, 4 );
		check.Equal( "", input.Mask, "aim loss clears" );
		input.Tap( 2, false, 5 );
		input.Refresh( true, 25 );
		check.Equal( "", input.Mask, "timeout clears" );
		check.Equal( -1, input.Tap( 13, false, 26 ), "guest reset refused" );
		check.Equal( -1, input.Tap( 13, true, 27 ), "reset requires confirmation" );
		check.Equal( -1, input.Tap( 13, true, 32 ), "confirmation expires" );
		check.Equal( 0, input.Tap( 13, true, 33 ), "confirmed reset" );
		check.Equal( "", input.Mask, "reset clears" );
	}

	static void Quiet( CircuitCheck check, CircuitKeypad pad, string why )
	{
		check.True( !CircuitTestRig.Bool( pad, "Grant" ) && !CircuitTestRig.Bool( pad, "Deny" ), why );
	}
}
