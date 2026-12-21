/// <summary>Restore both list wires and both output branches without copying a player.</summary>
public static class BuildkitPlayerFilterPasteTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var gate = (CircuitPlayerFilterGate)rig.Circuit( "gate.player_filter", Vector3.Zero, "filter_gate" );
			var allow = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( -96, 64, 0 ), "filter_allow" );
			var block = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( -96, -64, 0 ), "filter_block" );
			var yes = rig.Circuit( "display.lamp", new Vector3( 96, 64, 0 ), "filter_yes" );
			var no = rig.Circuit( "display.lamp", new Vector3( 96, -64, 0 ), "filter_no" );
			allow.Message = rig.Caller.SteamId.ToString();
			check.Equal( null, rig.Wire( allow, "Text", gate, "AllowList" ), "allow input" );
			check.Equal( null, rig.Wire( block, "Text", gate, "BlockList" ), "block input" );
			check.Equal( null, rig.Wire( gate, "Allowed", yes, "On" ), "allowed output" );
			check.Equal( null, rig.Wire( gate, "Blocked", no, "On" ), "blocked output" );
			CircuitSystem.Step( 0 );
			var text = rig.Copy( gate.GameObject );
			check.True( text is not null && rig.LastCount == 5, "copy filter assembly " + rig.LastReason );
			if ( text is null || rig.LastCount != 5 ) return check.Result();
			var reason = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			check.Equal( null, reason, "reload saved filter" );
			if ( reason is not null ) return check.Result();
			var roots = rig.Paste( Vector3.Up * 500 );
			CircuitSystem.Step( 0 );
			var copy = BuildkitRig.CircuitOn( roots, "filter_gate" ) as CircuitPlayerFilterGate;
			var a = BuildkitRig.CircuitOn( roots, "filter_allow" ) as CircuitConstant;
			var b = BuildkitRig.CircuitOn( roots, "filter_block" ) as CircuitConstant;
			var y = BuildkitRig.CircuitOn( roots, "filter_yes" );
			var n = BuildkitRig.CircuitOn( roots, "filter_no" );
			var ready = roots.Count == 5 && copy.IsValid() && a.IsValid() && b.IsValid() && y.IsValid() && n.IsValid() &&
				copy != gate && a != allow && b != block && y != yes && n != no;
			check.True( ready, "five independent roots " + rig.LastReason );
			if ( !ready ) return check.Result();
			check.True( a.Message == allow.Message && b.Message == block.Message &&
				Wired( a, "Text", copy, "AllowList" ) && Wired( b, "Text", copy, "BlockList" ) &&
				Wired( copy, "Allowed", y, "On" ) && Wired( copy, "Blocked", n, "On" ), "all four endpoints remapped" );
			check.True( !BuildkitRig.Bool( copy, "Allowed" ) && !BuildkitRig.Bool( copy, "Blocked" ), "no player on restore" );
			var player = CircuitValue.Of( rig.Player.GameObject );
			BuildkitRig.Feed( gate, "Player", player );
			BuildkitRig.Feed( copy, "Player", player );
			CircuitSystem.Step( 0 );
			check.True( BuildkitRig.Bool( copy, "Allowed" ) && !BuildkitRig.Bool( copy, "Blocked" ), "restored allow list" );
			b.Message = a.Message;
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.True( !BuildkitRig.Bool( copy, "Allowed" ) && BuildkitRig.Bool( copy, "Blocked" ), "copied block list wins" );
			check.True( BuildkitRig.Bool( gate, "Allowed" ) && !BuildkitRig.Bool( gate, "Blocked" ) &&
				Wired( block, "Text", gate, "BlockList" ) && Wired( gate, "Allowed", yes, "On" ), "original stays independent" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static bool Wired( CircuitComponent source, string output, CircuitComponent target, string input )
	{
		var wire = target.WireInto( input );
		return wire is not null && wire.IsLive && wire.Source == source && wire.Output == output;
	}
}
