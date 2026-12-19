/// <summary>
/// The chat library: print/hint go to the owner (cut to MaxPrintLength, limited per second),
/// runOnChat with chatClk/lastSaid/lastSpoke, the chat event, and hideChat.
/// </summary>
public static class CircuitChipChatLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			var printer = rig.Chip( "print(\"hello\", 1, vec(1, 2, 3))\nhint(\"note\", 2)" );
			var printed = CircuitChipTestRig.Runtime( printer ).Printed;
			check.Equal( 2, printed.Count, "print and hint" );
			check.True( printed.Count > 0 && printed[0].StartsWith( "hello 1 " ), "print joins its arguments with spaces: " + string.Join( "|", printed ) );

			policy.PrintsPerSecond = 2;
			policy.MaxPrintLength = 5;
			var spam = rig.Chip( "for (I = 1, 10) { print(\"abcdefgh\") }" );
			var lines = CircuitChipTestRig.Runtime( spam ).Printed;
			check.Equal( 2, lines.Count, "prints are limited per second" );
			check.True( lines.All( x => x.Length <= 5 ), "and cut to MaxPrintLength" );
			check.Equal( "", CircuitChipTestRig.Error( spam ), "dropping prints doesn't halt" );
			rig.Run( 50, 0.02f );
			var refilled = CircuitChipTestRig.Runtime( spam );
			check.True( refilled.Prints.CanTake, "the print budget refills over time" );
			policy.Reset();

			// Chat runs share the chip lanes like any run; here many runs in one tick are about what chat
			// does, so the time lanes (covered by the fairness and turn tests) are lifted.
			policy.OwnerTimePerTickMs = 0;
			policy.ServerTimePerTickMs = 0;
			var listener = rig.Chip( "@persist Heard Clk Said:string Who:entity\nif (first()) { runOnChat(1) }\nif (chatClk()) { Heard++\nClk = chatClk()\nSaid = lastSaid()\nWho = lastSpoke() }" );
			var hidden = CircuitChipSystem.Chat( listener, Connection.Local, "hi there" );
			check.Equal( 1.0, CircuitChipTestRig.Number( listener, "Heard" ), "runOnChat runs the chip for chat" );
			check.Equal( "hi there", CircuitChipTestRig.Text( listener, "Said" ), "lastSaid" );
			check.True( CircuitChipTestRig.Get( listener, "Who" ) == Player.FindLocalPlayer()?.GameObject, "lastSpoke is the speaker's player" );
			check.True( !hidden, "messages show unless hidden" );

			var deaf = rig.Chip( "@persist Heard\nif (chatClk()) { Heard++ }" );
			CircuitChipSystem.Chat( deaf, Connection.Local, "hi" );
			check.Equal( 0.0, CircuitChipTestRig.Number( deaf, "Heard" ), "without runOnChat the main body doesn't run" );

			var events = rig.Chip( "@persist Text:string Team\nevent chat(Who:entity, Said:string, T:number) { Text = Said\nif (Said == \"secret\") { hideChat(1) } }" );
			check.True( !CircuitChipSystem.Chat( events, Connection.Local, "open" ), "the chat event sees messages" );
			check.Equal( "open", CircuitChipTestRig.Text( events, "Text" ), "with the text" );
			check.True( CircuitChipSystem.Chat( events, Connection.Local, "secret" ), "hideChat(1) hides the message" );
			check.True( !CircuitChipSystem.Chat( events, Connection.Local, "after" ), "only that message" );
			check.True( !CircuitChipSystem.Chat( events, null, "nobody" ), "a speaker with no player isn't heard" );
			check.Equal( "after", CircuitChipTestRig.Text( events, "Text" ), "so the chip doesn't run for it" );

			// hideChat only hides the chip owner's own lines (unless the policy allows more).
			var other = rig.Chip( "@persist Text:string\nevent chat(Who:entity, Said:string, T:number) { Text = Said\nhideChat(1) }", default, false );
			check.True( !CircuitChipSystem.Chat( other, Connection.Local, "mine" ), "a chip can't hide someone else's line" );
			check.Equal( "mine", CircuitChipTestRig.Text( other, "Text" ), "though it still hears it" );
			policy.HideOthersChat = true;
			check.True( CircuitChipSystem.Chat( other, Connection.Local, "mine" ), "unless HideOthersChat allows it" );
			policy.Reset();
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
