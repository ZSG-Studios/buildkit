/// <summary>
/// The chip takes and gives what the new wires do (item 103): players, objects, positions, text and
/// lists with the wire's own conversions, asks a Player Filter, and never shows a wired secret.
/// </summary>
public static class CircuitChipConnectTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		var player = Player.FindForConnection( caller );
		if ( !Networking.IsHost || caller is null || !player.IsValid() ) return "Chip connection tests require a solo host player.";
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			Inputs( check, rig, player );
			Outputs( check, rig );
			People( check, rig, player, caller );
			Secret( check, rig );
		}
		finally
		{
			rig.Dispose();
			CircuitLimits.Links().Clear();
		}

		return check.Result();
	}

	static void Send( CircuitCheck check, CircuitChipTestRig rig, CircuitConnectProbe feed, CircuitValue value,
		CircuitType from, CircuitChipComponent chip, string input )
	{
		CircuitLimits.Reset();
		feed.Say( "O" + from, value );
		check.Equal( null, rig.Circuit.Wire( feed, "O" + from, chip, input ), $"{from} wires into {input}" );
		rig.Run( 3 );
	}

	static void Inputs( CircuitCheck check, CircuitChipTestRig rig, Player player )
	{
		var chip = rig.Chip( "@inputs Text:string Place:vector Count List:array Who:entity\n@persist T:string P:vector C N E:entity\n" +
			"T = Text\nP = Place\nC = Count\nN = List:count()\nE = Who" );
		var thing = rig.Circuit.Object( "connect_sample", new Vector3( 100, 200, 50 ) );
		var feeds = new CircuitConnectProbe[5];
		for ( var i = 0; i < feeds.Length; i++ ) feeds[i] = CircuitConnectProbe.Make( rig.Circuit );

		Send( check, rig, feeds[0], CircuitValue.Of( player.GameObject ), CircuitType.Entity, chip, "Text" );
		Send( check, rig, feeds[1], CircuitValue.Of( thing ), CircuitType.Entity, chip, "Place" );
		Send( check, rig, feeds[2], CircuitValue.Of( "12.5" ), CircuitType.String, chip, "Count" );
		Send( check, rig, feeds[3], CircuitValue.Of( thing ), CircuitType.Entity, chip, "List" );
		Send( check, rig, feeds[4], CircuitValue.ArrayOf( new[] { CircuitValue.Of( player.GameObject ) } ), CircuitType.Array, chip, "Who" );

		check.Equal( player.Network.Owner.DisplayName, CircuitChipTestRig.Text( chip, "T" ), "a player reads as their name" );
		check.True( CircuitChipTestRig.Get( chip, "P" ) is Vector3 at && at.Distance( thing.WorldPosition ) < 1, "an object reads as its position" );
		check.Equal( 12.5, CircuitChipTestRig.Number( chip, "C" ), "text reads as its number" );
		check.Equal( 1.0, CircuitChipTestRig.Number( chip, "N" ), "one object reads as a list of one" );
		check.Equal( player.GameObject, CircuitChipTestRig.Get( chip, "E" ), "a list gives its first player" );
		check.Equal( "", CircuitChipTestRig.Error( chip ), "no chip error" );
	}

	static void Outputs( CircuitCheck check, CircuitChipTestRig rig )
	{
		var chip = rig.Chip( "@outputs Me:entity List:array Name:string\nMe = entity()\nList = findPlayers()\nName = entity():toText()" );
		rig.Run( 3 );
		check.Equal( chip.GameObject, chip.Output( "Me" )?.Entity, "an object leaves the chip" );
		check.True( chip.Output( "List" ) is { } list && list.Items.Count > 0 && list.Items[0].Entity.IsValid(), "a list of players leaves the chip" );
		check.Equal( CircuitNames.Of( chip.GameObject ), chip.Output( "Name" )?.Text, "toText is the wire's own text" );
		var owned = rig.Chip( "@outputs Read:string Printed:string Shown:string\ninterval(20)\nRead = entity():name()\nPrinted = toString(entity())\nShown = entity():toText()" );
		// A chip runs as it is placed, before it can be renamed: its interval reads the new name.
		owned.GameObject.Name = "[76561198012345678] Camera";
		rig.Run( 3 );
		check.Equal( owned.GameObject.Name, owned.Output( "Read" )?.Text, "name() reads as it always did" );
		check.Equal( "entity(" + owned.GameObject.Name + ")", owned.Output( "Printed" )?.Text, "so does toString" );
		check.Equal( CircuitNames.Of( owned.GameObject ), owned.Output( "Shown" )?.Text, "toText is the player's name for it" );
		var screen = CircuitConnectProbe.Make( rig.Circuit );
		CircuitLimits.Reset();
		check.Equal( null, rig.Circuit.Wire( chip, "List", screen, "IString" ), "a chip's list wires into text" );
		check.True( screen.Input( "IString" ).Text.Length > 0, "and reads as names" );
	}

	static void People( CircuitCheck check, CircuitChipTestRig rig, Player player, Connection caller )
	{
		var owner = rig.Chip( "@persist N:string I:string H\nN = owner():playerName()\nI = owner():steamId()\nH = owner():health()" );
		check.Equal( caller.DisplayName, CircuitChipTestRig.Text( owner, "N" ), "a player's name" );
		check.Equal( caller.SteamId.ToString(), CircuitChipTestRig.Text( owner, "I" ), "a player's id" );
		check.Equal( (double)player.Health, CircuitChipTestRig.Number( owner, "H" ), "a player's health" );

		var filter = (CircuitPlayerFilterGate)rig.Circuit.Spawn( "gate.player_filter" );
		Ownable.Set( filter.GameObject, caller );
		filter.Who = CircuitFilterRule.EveryoneExceptListed;
		var asks = rig.Chip( "@inputs F:entity\n@persist Yes No\nYes = F:allows(owner())\nNo = F:allows(entity())" );
		var feed = CircuitConnectProbe.Make( rig.Circuit );
		Send( check, rig, feed, CircuitValue.Of( filter.GameObject ), CircuitType.Entity, asks, "F" );
		check.Equal( 1.0, CircuitChipTestRig.Number( asks, "Yes" ), "the filter lets the owner through" );
		check.Equal( 0.0, CircuitChipTestRig.Number( asks, "No" ), "and nothing that is no player" );
		var unowned = rig.Chip( "@inputs F:entity P:entity\n@persist Yes\nYes = F:allows(P)", owned: false );
		Send( check, rig, CircuitConnectProbe.Make( rig.Circuit ), CircuitValue.Of( filter.GameObject ), CircuitType.Entity, unowned, "F" );
		Send( check, rig, CircuitConnectProbe.Make( rig.Circuit ), CircuitValue.Of( player.GameObject ), CircuitType.Entity, unowned, "P" );
		check.Equal( 0.0, CircuitChipTestRig.Number( unowned, "Yes" ), "a chip whose owner may not change the filter gets no answer" );
		filter.Enabled = false;
		var gone = rig.Chip( "@persist Yes\nYes = noentity():allows(owner())" );
		check.Equal( 0.0, CircuitChipTestRig.Number( gone, "Yes" ), "no filter lets nobody through" );
	}

	static void Secret( CircuitCheck check, CircuitChipTestRig rig )
	{
		var constant = (CircuitConstant)rig.Circuit.Spawn( "input.constant" );
		constant.Secret = true;
		constant.Value = 4321;
		constant.Message = "hush-4321";
		constant.RunEvaluate();
		var chip = rig.Chip( "@inputs Code Word:string\n@persist Sum\nSum = Code + 1" );
		CircuitLimits.Reset();
		check.Equal( null, rig.Circuit.Wire( constant, "Out", chip, "Code" ), "a secret number wires into a chip" );
		check.Equal( null, rig.Circuit.Wire( constant, "Text", chip, "Word" ), "a secret text wires into a chip" );
		rig.Run( 3 );
		check.Equal( 4322.0, CircuitChipTestRig.Number( chip, "Sum" ), "the program uses it" );
		var shown = chip.Describe();
		check.True( !shown.Contains( "4321" ) && shown.Contains( CircuitSecrets.Stars ), "the chip's readout hides it: " + shown );
		check.Equal( "", CircuitChipTestRig.Error( chip ), "and no error" );
	}
}
