/// <summary>Lock, Toggle, Reset and setting inputs of the devices people press. Item 103.</summary>
public static class CircuitDeviceControlTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null ) return "requires solo host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Button( check, rig );
			Keypad( check, rig );
			Numpad( check, rig );
			FadingDoor( check, rig );
			OwnerAndFilter( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static CircuitConstant Source( CircuitTestRig rig, CircuitComponent target, string input )
	{
		var source = (CircuitConstant)rig.Spawn( "input.constant" );
		source.Value = 0;
		Ownable.Set( source.GameObject, Connection.Local );
		CircuitSystem.Step( 0 );
		var refused = rig.Wire( source, "Out", target, input );
		return refused is null ? source : null;
	}

	static void Drive( CircuitConstant source, float value )
	{
		CircuitSystem.Step( 0 );
		source.Value = value;
		CircuitSystem.Step( 0 );
	}

	static CircuitComponent Owned( CircuitTestRig rig, string id )
	{
		var part = rig.Spawn( id );
		Ownable.Set( part.GameObject, Connection.Local );
		return part;
	}

	static void Button( CircuitCheck check, CircuitTestRig rig )
	{
		var button = (CircuitButton)Owned( rig, "input.button" );
		button.Toggle = true;
		var flip = Source( rig, button, "Toggle" );
		var reset = Source( rig, button, "Reset" );
		check.True( flip is not null && reset is not null, "button control wires" );
		if ( flip is null || reset is null ) return;
		Drive( flip, 1 );
		check.True( button.IsOn && button.Output( "Active" ).IsOn, "a rising Toggle turns the button on" );
		Drive( flip, 1 );
		check.True( button.IsOn, "a held Toggle acts once" );
		Drive( flip, 0 );
		Drive( flip, 1 );
		check.True( !button.IsOn && !button.Output( "Active" ).IsOn, "the next rise turns it off" );
		Drive( flip, 0 );
		Drive( flip, 1 );
		Drive( reset, 1 );
		check.True( !button.IsOn, "Reset turns it off" );
	}

	static void Keypad( CircuitCheck check, CircuitTestRig rig )
	{
		var pad = (CircuitKeypad)Owned( rig, "input.keypad" );
		check.True( pad.Admit( Connection.Local ), "an unwired keypad lets everyone try" );
		var shut = Source( rig, pad, "Lock" );
		var reset = Source( rig, pad, "Reset" );
		check.True( shut is not null && reset is not null, "keypad control wires" );
		if ( shut is null || reset is null ) return;
		Drive( shut, 1 );
		check.True( !pad.Admit( Connection.Local ), "Lock refuses entry" );
		Drive( shut, 0 );
		check.True( pad.Admit( Connection.Local ), "unlocked again" );
		pad.Pulse( 1, Connection.Local.Id );
		Drive( reset, 1 );
		check.True( !pad.Output( "Grant" ).IsOn && pad.Output( "User" ).Entity is null, "Reset ends the pulse and the user" );
	}

	static void Numpad( CircuitCheck check, CircuitTestRig rig )
	{
		var key = (CircuitNumpadInput)Owned( rig, "input.numpad" );
		var shut = Source( rig, key, "Lock" );
		check.True( shut is not null, "numpad lock wire" );
		if ( shut is null ) return;
		key.PressKey( true );
		check.True( key.IsOn && key.Output( "Active" ).IsOn, "the key still works" );
		Drive( shut, 1 );
		check.True( !key.IsOn, "Lock holds it off" );
		key.PressKey( false );
		key.PressKey( true );
		check.True( !key.IsOn, "a locked key does nothing" );
	}

	static void OwnerAndFilter( CircuitCheck check, CircuitTestRig rig )
	{
		var me = Connection.Local.SteamId.ToString();
		OwnerPasses( check, rig, "a list without the owner", CircuitFilterRule.ListedPlayers, "+76561198000000001" );
		OwnerPasses( check, rig, "a blocked owner", CircuitFilterRule.EveryoneExceptListed, "-" + me );
	}

	static void OwnerPasses( CircuitCheck check, CircuitTestRig rig, string name, CircuitFilterRule rule, string players )
	{
		var filter = (CircuitPlayerFilterGate)Owned( rig, "gate.player_filter" );
		filter.Who = rule;
		filter.Players = players;
		var button = (CircuitButton)Owned( rig, "input.button" );
		var pad = (CircuitKeypad)Owned( rig, "input.keypad" );
		var mount = rig.Object( "item103_door", new Vector3( 4096, -2048, 4096 ) );
		Ownable.Set( mount, Connection.Local );
		var door = mount.AddComponent<CircuitDoorDevice>();
		door.CatalogId = "control.door";
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( filter, "Filter", button, "Filter" ) is null &&
			rig.Wire( filter, "Filter", pad, "Filter" ) is null &&
			rig.Wire( filter, "Filter", door, "Filter" ) is null, name + " wires" );
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
		check.True( pad.Admit( Connection.Local ), "the owner passes " + name );
		check.True( button.Admit( Connection.Local ), "the owner's button passes " + name );
		check.True( door.Admit( Connection.Local ), "the owner's door passes " + name );
		// Without an owner there is no exception.
		pad.GameObject.GetComponent<Ownable>().Destroy();
		CircuitSystem.Step( 0 );
		check.True( !pad.Admit( Connection.Local ), "an ownerless device keeps to " + name );
	}

	static void FadingDoor( CircuitCheck check, CircuitTestRig rig )
	{
		var go = rig.Keep( new GameObject( false, "item103_fading" ) );
		go.WorldPosition = new Vector3( 3584, -2048, 4096 );
		Ownable.Set( go, Connection.Local );
		var prop = go.AddComponent<Prop>();
		prop.IsStatic = true;
		prop.Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = new Vector3( 12, 72, 84 );
		go.Enabled = true;
		var door = go.AddComponent<CircuitFadingDoor>();
		door.CatalogId = "control.fading_door";
		var flip = Source( rig, door, "Toggle" );
		var mode = Source( rig, door, "Activation" );
		check.True( flip is not null && mode is not null, "fading door control wires" );
		if ( flip is null || mode is null ) return;
		Drive( flip, 1 );
		check.True( door.IsOpen, "Toggle opens" );
		door.RunThink( 5f );
		check.True( door.IsOpen, "a toggled door does not time out" );
		Drive( flip, 0 );
		check.True( door.IsOpen, "the falling edge keeps it open" );
		Drive( flip, 1 );
		rig.Run( 2, 0.2f );
		check.True( !door.IsOpen, "Toggle shuts it" );
		Drive( mode, 2 );
		check.True( !door.IsOpen, "a mode setting is never an open command" );
	}
}
