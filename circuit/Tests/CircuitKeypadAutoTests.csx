/// <summary>Move only disposable targets under the host's actual ray. Never move the player.</summary>
public static class CircuitKeypadAutoTests
{
	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || !player.IsValid() || player.Network.Owner != caller )
			return "requires a local host pawn";
		var check = new CircuitCheck();
		var keys = new CircuitKeypadInput();
		check.True( keys.Tap( 11, false, 0 ) == 0 && keys.Mask == "", "empty OK requests permission without digits" );
		keys.Tap( 13, true, 1 );
		check.True( keys.Tap( 11, true, 2 ) < 0 && keys.Mask == "", "OK cancels reset without entering" );
		keys.Tap( 0, true, 3 );
		check.True( keys.Tap( 11, true, 4 ) < 0 && keys.Mask == "*", "partial PIN never requests automatic entry" );
		keys.Tap( 2, true, 5 );
		keys.Tap( 3, true, 6 );
		keys.Tap( 4, true, 7 );
		var entry = keys.Tap( 11, true, 8 );
		check.True( entry == 10234 && keys.Mask == "", "manual entry preserves leading zero and clears mask" );
		var session = new CircuitKeypadSession( caller.Id, entry );
		check.True( session.Attempt( entry + 1, 0 ) == -1 && session.Attempt( entry + 1, 1 ) == -1 &&
			session.Attempt( entry + 1, 2 ) == -1 && session.AttemptAuthorized( 16 ) == 0 &&
			session.AttemptAuthorized( 17 ) == 1, "automatic entry shares the manual lockout" );

		var rig = new CircuitTestRig();
		var hooks = CircuitHost.Hooks();
		var stand = new CircuitHostStand { Next = hooks.Host };
		hooks.Host = stand;
		var previous = CircuitKeypadAccess.Current();
		try
		{
			var pad = (CircuitKeypad)rig.Spawn( "input.keypad" );
			var root = rig.Object( "circuit_test_keypad_door" );
			Ownable.Set( pad.GameObject, caller );
			Ownable.Set( root, caller );
			var door = root.AddComponent<CircuitDoorDevice>();
			door.Configure( "keypad" );
			stand.PressRule = ( CircuitComponent part, Connection who ) => who == caller && (part == pad || part == door);
			var box = pad.GameObject.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 2, 14, 20 );
			Position( box, player );
			Aim( box, player, CircuitKeypadLayout.Surface( pad.GameObject ).PointToWorld( CircuitKeypadLayout.Centre( 11 ) ) );
			if ( pad.AimedKey( player ) != 11 ) return "standalone pad OK not in clear sight";
			var server = new CircuitKeypadServer();
			server.Submit( pad, caller, CircuitKeypad.Enter, 0, true );
			check.True( !CircuitTestRig.Bool( pad, "Grant" ), "empty OK needs a configured pad" );
			server.Submit( pad, caller, CircuitKeypad.Configure, entry, false );
			server.Submit( pad, caller, CircuitKeypad.Enter, 0, false );
			check.True( !CircuitTestRig.Bool( pad, "Grant" ), "nonphysical empty request cannot grant" );
			server.Submit( pad, caller, CircuitKeypad.Enter, 0, true );
			check.True( CircuitTestRig.Bool( pad, "Grant" ) && !CircuitTestRig.Bool( pad, "Deny" ) &&
				pad.Mask == "", "owner physical OK grants without typing" );
			server.Submit( pad, caller, CircuitKeypad.Reset, 0, false );
			server.Submit( pad, caller, CircuitKeypad.Enter, 0, true );
			check.True( !CircuitTestRig.Bool( pad, "Grant" ), "reset removes shortcut" );
			server.Submit( pad, caller, CircuitKeypad.Configure, entry, false );
			server.Submit( pad, caller, CircuitKeypad.Enter, entry + 1, true );
			check.True( CircuitTestRig.Bool( pad, "Deny" ) && !CircuitTestRig.Bool( pad, "Grant" ), "wrong manual entry stays wrong for owner" );
			server.Submit( pad, caller, CircuitKeypad.Configure, entry, false );
			server.Submit( pad, caller, CircuitKeypad.Enter, entry, true );
			check.True( CircuitTestRig.Bool( pad, "Grant" ), "manual physical OK still works" );
			server.Forget( pad );
			box.Enabled = false;
			Door( check, player, door, entry );
			root.Enabled = false;
			// A game-owned leaf without an Ownable exercises the grant callback even in solo.
			var managed = rig.Object( "circuit_test_keypad_managed" );
			var guestDoor = managed.AddComponent<CircuitDoorDevice>();
			guestDoor.Configure( "keypad" );
			stand.PressRule = ( CircuitComponent part, Connection who ) => who == caller && part == guestDoor;
			Door( check, player, guestDoor, entry );
		}
		finally
		{
			stand.PressRule = null;
			hooks.Host = stand.Next;
			CircuitKeypadAccess.Install( previous );
			rig.Dispose();
		}
		return check.Result();
	}

	static void Position( BoxCollider box, Player player )
	{
		var ray = player.EyeTransform.ForwardRay;
		box.GameObject.WorldTransform = new Transform( ray.Project( 44f ), Rotation.LookAt( -ray.Forward ) );
	}

	static void Aim( BoxCollider box, Player player, Vector3 point )
	{
		box.Enabled = false;
		box.GameObject.WorldPosition += player.EyeTransform.ForwardRay.Project( 44f ) - point;
		box.Enabled = true;
	}

	static void Press( CircuitCheck check, Player player, CircuitDoorDevice door, BoxCollider box, int key, int entry )
	{
		var point = key < 0 ? CircuitDoorMount.Pose( door.GameObject, "keypad" ).Position :
			door.KeypadFace().PointToWorld( CircuitKeypadLayout.Centre( key, true ) );
		Aim( box, player, point );
		check.Equal( key, door.Aim( player ), "physical door aim" );
		CircuitDoorAccess.Hooks().Submit( new CircuitDoorPress { Device = door, Caller = Connection.Local, Key = key, Entry = entry } );
	}

	static void Door( CircuitCheck check, Player player, CircuitDoorDevice door, int entry )
	{
		var root = door.GameObject;
		var box = root.AddComponent<BoxCollider>();
		box.Scale = new Vector3( 2, 36, 84 );
		Position( box, player );
		var api = CircuitDoorApi.Hooks();
		var supported = api.Supported;
		var allowed = api.Allowed;
		var open = api.Open;
		var locked = api.Locked;
		var act = api.Act;
		var calls = 0;
		var moves = 0;
		var secured = true;
		var permitted = true;
		var approved = true;
		var managed = door.Owner is null;
		try
		{
			api.Supported = go => go == root;
			api.Open = go => false;
			api.Locked = go => secured;
			api.Allowed = ( go, who, verb ) => go == root && who == Connection.Local && permitted;
			CircuitKeypadAccess.Install( ( who, target ) => managed && approved && who == Connection.Local && target == root );
			api.Act = ( go, who, verb ) =>
			{
				if ( go != root || who != Connection.Local ) return false;
				if ( verb == "open" ) { moves++; return true; }
				if ( verb != "unlock" || !secured ) return false;
				secured = false;
				calls++;
				return true;
			};
			Press( check, player, door, box, 11, 0 );
			Press( check, player, door, box, -1, 0 );
			check.Equal( 0, calls, "unconfigured door never unlocks automatically" );
			// The external game permits configuration while unlocked and owns the latch.
			secured = false;
			Press( check, player, door, box, 12, entry );
			secured = true;
			Press( check, player, door, box, 11, 0 );
			check.True( calls == 1 && !secured && moves == 0, "approved empty OK only unlocks" );
			check.True( !door.RelockPending && door.UnlockUntil == 0, "game unlock has no local timer" );
			Press( check, player, door, box, -1, 0 );
			check.True( calls == 1 && moves == 1, "separate handle press opens unlocked door" );
			Press( check, player, door, box, 12, entry );
			secured = true;
			if ( managed )
			{
				approved = false;
				Press( check, player, door, box, 11, 0 );
				Press( check, player, door, box, -1, 0 );
				check.True( secured && calls == 1, "revoked approval blocks both shortcuts despite game permission" );
				approved = true;
			}
			permitted = false;
			Press( check, player, door, box, -1, 0 );
			check.True( secured && calls == 1, "game policy revocation blocks lever" );
			permitted = true;
			secured = false;
			Press( check, player, door, box, 12, entry );
			secured = true;
			Press( check, player, door, box, -1, 0 );
			check.True( calls == 2 && !secured && moves == 1, "approved locked lever only unlocks" );
			Press( check, player, door, box, 12, entry );
			approved = false;
			secured = true;
			Press( check, player, door, box, 11, entry );
			check.True( calls == 3 && !secured && moves == 1, "manual PIN unlocks without movement" );
			approved = true;
			Press( check, player, door, box, 13, 0 );
			secured = true;
			Press( check, player, door, box, -1, 0 );
			check.True( secured && calls == 3 && moves == 1, "reset removes door shortcut" );
		}
		finally
		{
			api.Supported = supported;
			api.Allowed = allowed;
			api.Open = open;
			api.Locked = locked;
			api.Act = act;
		}
	}
}
