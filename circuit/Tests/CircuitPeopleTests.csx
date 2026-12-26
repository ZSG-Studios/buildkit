/// <summary>Player Filter rules, the finder's list and pick, and the Zone, Player Info and Object Info sensors.</summary>
public static class CircuitPeopleTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || !player.IsValid() || Player.FindForConnection( caller ) != player )
			return "People tests require a connected local host player.";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var hidden = limits.AllowHiddenPlayers;
		try
		{
			limits.AllowHiddenPlayers = true;
			Filter( check, rig, caller, player );
			Zone( check, rig, player );
			Walls( check, rig, player );
			Info( check, rig, caller, player );
			Finder( check, rig );
		}
		finally
		{
			limits.AllowHiddenPlayers = hidden;
			rig.Dispose();
		}
		return check.Result();
	}

	static void Filter( CircuitCheck check, CircuitTestRig rig, Connection caller, Player player )
	{
		var id = caller.SteamId.ToString();
		var gate = (CircuitPlayerFilterGate)rig.Spawn( "gate.player_filter" );
		var other = rig.Object( "not a player" );
		rig.Feed( gate, "Player", CircuitValue.Of( player.GameObject ) );

		gate.Who = CircuitFilterRule.Me;
		gate.RunEvaluate();
		check.True( !CircuitTestRig.Bool( gate, "Allowed" ), "Me admits nobody while the part has no owner" );
		Ownable.Set( gate.GameObject, caller );
		gate.RunEvaluate();
		check.True( CircuitTestRig.Bool( gate, "Allowed" ), "Me admits the owner" );
		check.True( gate.Output( "Player" ).Entity == player.GameObject, "and passes the player on" );
		check.True( gate.Output( "Filter" ).Entity == gate.GameObject, "the Filter output is the part" );
		check.True( gate.Output( "Players" ).Items.Any( x => x.Entity == player.GameObject ), "the list holds them" );
		check.True( CircuitFilters.Passes( gate.GameObject, player.GameObject ), "another part may ask it" );
		check.True( !CircuitFilters.Passes( gate.GameObject, other ), "a thing that is not a player never passes" );
		check.True( !CircuitFilters.Passes( other, player.GameObject ), "and an object that is no filter passes nobody" );

		gate.Who = CircuitFilterRule.ListedPlayers;
		gate.RunEvaluate();
		check.True( !CircuitTestRig.Bool( gate, "Allowed" ) && !gate.Output( "Player" ).Entity.IsValid(), "an empty list admits nobody" );
		rig.Feed( gate, "AllowList", CircuitValue.Of( player.GameObject ) );
		check.True( CircuitTestRig.Bool( gate, "Allowed" ), "AllowList takes a player" );
		rig.Feed( gate, "AllowList", CircuitValue.ArrayOf( new[] { CircuitValue.Of( other ), CircuitValue.Of( player.GameObject ) } ) );
		check.True( CircuitTestRig.Bool( gate, "Allowed" ), "and a list" );
		rig.Feed( gate, "BlockList", CircuitValue.Of( player.GameObject ) );
		check.True( !CircuitTestRig.Bool( gate, "Allowed" ) && CircuitTestRig.Bool( gate, "Blocked" ), "a blocked player is refused by every rule" );
		check.True( !CircuitTestRig.Bool( gate, "Allowed" ) && !gate.Output( "Player" ).Entity.IsValid(), "and none is passed on" );
		check.True( gate.Output( "Filter" ).Entity == gate.GameObject && !CircuitFilters.Passes( gate.GameObject, player.GameObject ),
			"the filter still blocks them wherever it is wired" );
		rig.Feed( gate, "BlockList", "" );
		rig.Feed( gate, "AllowList", "" );
		// A picked player is kept by SteamID, so the choice outlives their player object.
		gate.Players = "+" + id;
		gate.RunEvaluate();
		check.True( CircuitTestRig.Bool( gate, "Allowed" ), "a picked player passes" );
		check.True( gate.NameOf( id ).Length > 0, "and the part remembers their name" );
		// The released filter saved its lists and no rule.
		var released = rig.Object( "released filter", Vector3.Zero ).AddComponent<CircuitPlayerFilterGate>();
		var saved = new System.Text.Json.Nodes.JsonObject();
		saved["Players"] = "+" + id;
		released.DeserializeImmediately( saved );
		check.True( released.Ports.FindInput( "AllowList" ).Type == CircuitType.String &&
			released.Ports.FindInput( "BlockList" ).Type == CircuitType.String, "empty list inputs are text, as released" );
		check.True( released.Who == CircuitFilterRule.Lists && released.Players == "+" + id, "a released filter loads as My lists, as before" );
		foreach ( var unknown in new[] { "MeAndMyFriends", "Everyone", "" } )
		{
			released.Who = CircuitFilterRule.EveryoneExceptListed;
			var odd = new System.Text.Json.Nodes.JsonObject();
			odd["Rule"] = unknown;
			released.DeserializeImmediately( odd );
			check.True( released.Who == CircuitFilterRule.Me, "an unknown rule admits the owner only: " + unknown );
		}
		check.True( gate.MayChange( caller ), "the owner may change the list" );
		gate.Players = "";

		gate.Who = CircuitFilterRule.EveryoneExceptListed;
		gate.RunEvaluate();
		check.True( CircuitTestRig.Bool( gate, "Allowed" ), "everyone but the listed" );
		gate.Players = "-" + id;
		gate.RunEvaluate();
		check.True( !CircuitTestRig.Bool( gate, "Allowed" ), "a listed one is left out" );
		gate.Players = "";
	}

	static void Walls( CircuitCheck check, CircuitTestRig rig, Player player )
	{
		var limits = CircuitHost.Limits();
		var body = player.GameObject;
		var origin = CircuitSensorRead.Middle( body ) + Vector3.Forward * 120;
		var zone = rig.Object( "walled zone", origin ).AddComponent<CircuitZone>();
		var block = rig.Object( "between", CircuitSensorRead.Middle( body ) + Vector3.Forward * 60 );
		var box = block.AddComponent<BoxCollider>();
		limits.AllowHiddenPlayers = false;

		box.Scale = new Vector3( 4, 24, 24 );
		check.True( !CircuitZone.Blocks( block ), "a crate is not a wall" );
		zone.Scan();
		check.True( CircuitTestRig.Bool( zone, "Inside" ), "a small thing in between hides nobody" );
		box.Scale = new Vector3( 4, 240, 240 );
		check.True( CircuitZone.Blocks( block ), "a plate that size is" );
		zone.Scan();
		check.True( !CircuitTestRig.Bool( zone, "Inside" ), "a zone does not look through a wall" );
		limits.AllowHiddenPlayers = true;
		zone.Scan();
		check.True( CircuitTestRig.Bool( zone, "Inside" ), "unless the server allows hidden players" );
		check.Near( zone.Reach, CircuitRangeSync.Local( zone ), 0.01f, "the range guide draws its reach" );
	}

	static void Zone( CircuitCheck check, CircuitTestRig rig, Player player )
	{
		var near = player.GameObject.WorldPosition + Vector3.Up * 36;
		var zone = rig.Object( "zone", near ).AddComponent<CircuitZone>();
		zone.Range = 64;
		zone.Scan();
		check.True( CircuitTestRig.Bool( zone, "Inside" ) && CircuitTestRig.Bool( zone, "Entered" ), "somebody came in" );
		check.True( zone.Output( "Entrant" ).Entity == player.GameObject, "and who" );
		zone.Scan();
		check.True( !CircuitTestRig.Bool( zone, "Entered" ) && CircuitTestRig.Number( zone, "Count" ) >= 1, "one pulse, still inside" );
		zone.GameObject.WorldPosition = near + Vector3.Up * 5000;
		zone.Scan();
		check.True( CircuitTestRig.Bool( zone, "Left" ) && !CircuitTestRig.Bool( zone, "Inside" ), "somebody went" );
		check.True( zone.Output( "Leaver" ).Entity == player.GameObject, "and who" );
		check.Equal( 0.0, CircuitTestRig.Number( zone, "Count" ), "nobody left inside" );
	}

	static void Info( CircuitCheck check, CircuitTestRig rig, Connection caller, Player player )
	{
		var info = rig.Object( "player info" ).AddComponent<CircuitPlayerInfo>();
		rig.Feed( info, "Player", CircuitValue.Of( player.GameObject ) );
		info.Read();
		check.Equal( caller.DisplayName, CircuitTestRig.Text( info, "Name" ), "the name" );
		check.Equal( caller.SteamId.ToString(), CircuitTestRig.Text( info, "SteamID" ), "the SteamID as text" );
		check.Near( player.GameObject.WorldPosition, CircuitTestRig.Vector( info, "Position" ), 1f, "where they are" );
		rig.Feed( info, "Player", CircuitValue.Of( (GameObject)null ) );
		info.Read();
		check.True( !CircuitTestRig.Bool( info, "Found" ) && CircuitTestRig.Vector( info, "Position" ) == Vector3.Zero, "nothing kept without a player" );

		var box = rig.Object( "thing", new Vector3( 100, 200, 300 ) );
		Ownable.Set( box, caller );
		var read = rig.Object( "object info" ).AddComponent<CircuitObjectInfo>();
		rig.Feed( read, "Object", CircuitValue.Of( box ) );
		read.Read();
		check.Near( box.WorldPosition, CircuitTestRig.Vector( read, "Position" ), 0.1f, "an object's position" );
		check.True( read.Output( "Owner" ).Entity == player.GameObject, "and its owner" );
	}

	static void Finder( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( -3000, -3000, 2000 );
		var finder = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", origin );
		finder.Players = false;
		finder.Range = 300;
		var near = Body( rig, origin + new Vector3( 100, 0, 0 ) );
		var far = Body( rig, origin + new Vector3( 0, 200, 0 ) );
		finder.Search();
		check.Equal( 2, finder.Output( "Targets" ).Items.Count, "the list of targets" );
		check.True( finder.Output( "Target" ).Entity == near, "nearest first" );
		finder.Pick = CircuitFinderPick.Farthest;
		finder.Search();
		check.True( finder.Output( "Target" ).Entity == far, "or farthest" );
		var wanted = (CircuitConstant)rig.Spawn( "input.constant" );
		wanted.Value = 150;
		CircuitSystem.Step( 0 );
		check.Equal( null, rig.Wire( wanted, "Out", finder, "Range" ), "a number wires into Range" );
		check.Near( 300f, finder.Range, 0.01f, "a wired Range leaves the setting" );
		check.Near( 150f, finder.Reach, 0.01f, "and replaces it while wired" );
	}

	static GameObject Body( CircuitTestRig rig, Vector3 position )
	{
		var go = rig.Object( "finder body", position );
		go.AddComponent<BoxCollider>().Scale = new Vector3( 16, 16, 16 );
		go.AddComponent<Rigidbody>().Gravity = false;
		return go;
	}
}
