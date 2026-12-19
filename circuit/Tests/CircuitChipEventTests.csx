/// <summary>
/// Chip events and timing: event tick, input, chat and removed; interval, timer, runOnTick and
/// runOnChat with clk(), clk(Name), tickClk() and chatClk(); reset() restarting the chip.
/// </summary>
public static class CircuitChipEventTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var tick = rig.Chip( "@outputs Ticks\nevent tick() { Ticks++ }" );
			rig.Run( 3 );
			check.Equal( 3.0, CircuitTestRig.Number( tick, "Ticks" ), "event tick runs every tick" );

			var input = rig.Chip( "@inputs A B\n@outputs Last:string Count\nevent input(Name:string) { Last = Name, Count++ }" );
			rig.Circuit.Feed( input, "B", 1.0 );
			check.Equal( "B", CircuitTestRig.Text( input, "Last" ), "event input gets the input's name" );
			rig.Circuit.Feed( input, "A", 1.0 );
			check.Equal( 2.0, CircuitTestRig.Number( input, "Count" ), "once per changed input" );

			var interval = rig.Chip( "@outputs Clks\ninterval(100)\nif (clk()) { Clks++ }" );
			rig.Run( 4, 0.02f );
			check.Equal( 0.0, CircuitTestRig.Number( interval, "Clks" ), "not before 100 ms" );
			rig.Run( 2, 0.02f );
			check.Equal( 1.0, CircuitTestRig.Number( interval, "Clks" ), "interval runs after 100 ms" );
			rig.Run( 5, 0.02f );
			check.Equal( 2.0, CircuitTestRig.Number( interval, "Clks" ), "and keeps going when renewed" );

			var timer = rig.Chip( "@outputs A B\nif (first()) { timer(\"a\", 50), timer(\"b\", 1000) }\nif (clk(\"a\")) { A++ }\nif (clk(\"b\")) { B++ }" );
			rig.Run( 3, 0.02f );
			check.Equal( 1.0, CircuitTestRig.Number( timer, "A" ), "timer a fires" );
			check.Equal( 0.0, CircuitTestRig.Number( timer, "B" ), "timer b not yet" );
			check.True( CircuitChipTestRig.Runtime( timer ).Timers.ContainsKey( "b" ), "timer b is pending" );

			var stop = rig.Chip( "@outputs A\nif (first()) { timer(\"a\", 20), stoptimer(\"a\") }\nif (clk(\"a\")) { A++ }" );
			rig.Run( 3, 0.02f );
			check.Equal( 0.0, CircuitTestRig.Number( stop, "A" ), "stoptimer cancels" );

			var onTick = rig.Chip( "@outputs N\nrunOnTick(1)\nif (tickClk()) { N++ }" );
			rig.Run( 2 );
			check.Equal( 2.0, CircuitTestRig.Number( onTick, "N" ), "runOnTick runs the main body every tick" );

			var chat = rig.Chip( "@outputs Heard:string Hid\nrunOnChat(1)\nif (chatClk()) { Heard = lastSaid(), hideChat(1) }" );
			var hidden = CircuitChipSystem.Chat( chat, Connection.Local, "hello" );
			check.Equal( "hello", CircuitTestRig.Text( chat, "Heard" ), "runOnChat runs with lastSaid()" );
			check.True( hidden, "hideChat(1) hides the message" );

			var chatEvent = rig.Chip( "@outputs Said:string\nevent chat(Who:entity, Text:string, Team:number) { Said = Text }" );
			check.True( !CircuitChipSystem.Chat( chatEvent, Connection.Local, "hi there" ), "not hidden unless asked" );
			check.Equal( "hi there", CircuitTestRig.Text( chatEvent, "Said" ), "event chat" );

			var removed = rig.Chip( "@outputs X\nevent removed(Resetting:number) { print(\"bye \" + Resetting) }" );
			var runtime = CircuitChipTestRig.Runtime( removed );
			CircuitChipSystem.Restart( removed );
			check.True( runtime.Printed.Contains( "bye 1" ), "removed runs with 1 when the chip restarts" );

			var reset = rig.Chip( "@outputs N\n@persist P\nP++\nN = P\nevent tick() { if (P < 3) { reset() } }" );
			rig.Run( 1 );
			rig.Run( 1 );
			check.Equal( 1.0, CircuitTestRig.Number( reset, "N" ), "reset() restarts with fresh variables" );

			check.True( CircuitChipTestRig.Errors( "event tick(X) { }" ).Contains( "tick" ), "event signature is checked" );
			check.True( CircuitChipTestRig.Errors( "event nope() { }" ).Contains( "nope" ), "unknown event" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
