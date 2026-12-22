/// <summary>Use a real player and Constant.Text, including topology changes with no value change.</summary>
public static class CircuitPlayerFilterTests
{
	static void Expect( CircuitCheck check, CircuitPlayerFilterGate gate, bool allowed, bool blocked, string label )
	{
		check.True( gate.Output( "Allowed" ).IsOn == allowed && gate.Output( "Blocked" ).IsOn == blocked, label );
	}

	public static string Run()
	{
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || !player.IsValid() || Player.FindForConnection( caller ) != player )
			return "Player Filter requires a connected local host player.";
		var id = caller.SteamId.ToString();
		if ( !long.TryParse( id, out var value ) || value <= 76561197960265728L || value > 76561202255233023L )
			return "Player Filter requires a real individual SteamID64.";
		var other = (value == 76561202255233023L ? value - 1 : value + 1).ToString();
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var gate = (CircuitPlayerFilterGate)rig.Spawn( "gate.player_filter" );
			var constant = (CircuitConstant)rig.Spawn( "input.constant" );
			Ownable.Set( gate.GameObject, caller );
			Ownable.Set( constant.GameObject, caller );
			Expect( check, gate, false, false, "no player" );
			rig.Feed( gate, "Player", CircuitValue.Of( player.GameObject ) );
			Expect( check, gate, false, true, "empty lists deny" );
			var place = new CircuitPlacer( true );
			place.Choose( "gate.player_filter" );
			var sheet = new CircuitCatalogSheet( place, true );
			try
			{
				var picker = sheet.Descendants.OfType<CircuitPlayerPicker>().FirstOrDefault();
				check.True( picker is not null && picker.Descendants.Any( x => x.HasClass( "filter-avatar" ) ) &&
					picker.Descendants.Any( x => x.HasClass( "filter-selected" ) ) && picker.Descendants.Any( x => x.HasClass( "filter-allow" ) ) &&
					picker.Descendants.Any( x => x.HasClass( "filter-block" ) ), "connected player shown with both choices" );
				if ( picker is not null )
				{
					var values = new CircuitDraftValues( place );
					picker.ChoosePlayer( id, "+" );
					gate.Players = Json.FromNode<string>( values.Read( "Players" ) );
					gate.RunEvaluate();
					Expect( check, gate, true, false, "chosen without a Constant" );
					picker.ChoosePlayer( id, "-" );
					gate.Players = Json.FromNode<string>( values.Read( "Players" ) );
					gate.RunEvaluate();
					Expect( check, gate, false, true, "move to blocked" );
					picker.ChoosePlayer( other, "+" );
					picker.ChoosePlayer( id, "" );
					check.Equal( "+" + other, Json.FromNode<string>( values.Read( "Players" ) ), "remove keeps offline player" );
					place.Choose( "gate.add" );
					picker.ChoosePlayer( id, "+" );
					check.True( place.Settings is null, "old picker cannot change another gate" );
				}
			}
			finally { sheet.Delete( true ); }
			gate.Players = "-" + other;
			gate.RunEvaluate();
			Expect( check, gate, true, false, "block only permits others" );
			gate.Players = "+" + id + ",-" + id;
			gate.RunEvaluate();
			Expect( check, gate, false, true, "conflicting saved IDs deny" );
			gate.Players = "";
			gate.RunEvaluate();

			rig.Feed( gate, "BlockList", other );
			Expect( check, gate, true, false, "block only permits unlisted player" );
			check.Equal( null, rig.Wire( constant, "Text", gate, "AllowList" ), "wire empty Constant.Text" );
			rig.Run( 2, 0.02f );
			Expect( check, gate, false, true, "wired empty allow list denies" );
			constant.Message = other;
			rig.Run( 2, 0.02f );
			Expect( check, gate, false, true, "adjacent SteamID is distinct" );
			constant.Message = other + ", " + id + "\r\n" + other;
			rig.Run( 2, 0.02f );
			Expect( check, gate, true, false, "mixed separators and exact match" );
			rig.Feed( gate, "BlockList", other + " " + id );
			Expect( check, gate, false, true, "block wins" );
			rig.Feed( gate, "BlockList", other + ",bad" );
			Expect( check, gate, false, true, "malformed block denies" );
			rig.Feed( gate, "BlockList", "" );
			Expect( check, gate, true, false, "allow alone" );
			foreach ( var bad in new[] { " ,\n ", "0" + id, id + "0", id + ",bad", id + ";", "+ " + id, "00000000000000000" } )
			{
				constant.Message = bad;
				rig.Run( 2, 0.02f );
				Expect( check, gate, false, true, "invalid allow list " + bad );
			}
			constant.Message = id;
			rig.Run( 2, 0.02f );
			Expect( check, gate, true, false, "valid again" );
			gate.Players = "-" + id;
			gate.RunEvaluate();
			Expect( check, gate, false, true, "saved block overrides wired allowance" );
			gate.Players = "+" + other;
			gate.RunEvaluate();
			Expect( check, gate, false, true, "wired allowance cannot bypass saved list" );
			gate.Players = "";
			gate.RunEvaluate();
			var prop = rig.Object( id );
			Ownable.Set( prop, caller );
			prop.Tags.Add( "player" );
			rig.Feed( gate, "Player", CircuitValue.Of( prop ) );
			Expect( check, gate, false, false, "owned prop with player tag and matching name is not a player" );
			rig.Feed( gate, "Player", CircuitValue.Of( player.GameObject ) );
			Expect( check, gate, true, false, "real player restored" );
			gate.Accept( "Player", CircuitValue.Of( (GameObject)null ) );
			gate.RunThink( 0 );
			Expect( check, gate, false, false, "lost player cleared without an evaluation" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
