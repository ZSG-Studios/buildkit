/// <summary>Command matching accepts only configured phrases and returns only an ordinal.</summary>
public static class CircuitVoiceCommandsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		const string commands = "open hatch, Lights-On, driver's seat";
		check.True( CircuitVoiceCommands.Valid( commands ), "three explicit commands fit the token rules" );
		check.Equal( 3, CircuitVoiceCommands.Count( commands ), "exact configured count" );
		check.Equal( 1, CircuitVoiceCommands.Match( commands, "  OPEN   HATCH  " ), "whole phrase by ordinal with case and spacing normalized" );
		check.Equal( 2, CircuitVoiceCommands.Match( commands, "lights-on" ), "hyphen remains part of the configured phrase" );
		check.Equal( 3, CircuitVoiceCommands.Match( commands, "Driver's Seat" ), "apostrophe remains part of the configured phrase" );
		foreach ( var phrase in new[] { null, "", "open", "please open hatch", "open hatch now", "lights on", "lights-on!" } )
			check.Equal( 0, CircuitVoiceCommands.Match( commands, phrase ), "no substring, prefix, punctuation rewrite or open dictation match" );

		for ( var index = 1; index <= 3; index++ )
			check.True( CircuitVoiceCommands.Contains( commands, index ), "configured ordinal " + index );
		foreach ( var index in new[] { -1, 0, 4, int.MaxValue } )
			check.True( !CircuitVoiceCommands.Contains( commands, index ), "out-of-range ordinal " + index );

		const string eight = "one\ntwo\nthree\nfour\nfive\nsix\nseven\neight";
		check.True( CircuitVoiceCommands.Valid( eight ), "eight commands separated by newlines" );
		check.Equal( 8, CircuitVoiceCommands.Match( eight, "EIGHT" ), "last legal ordinal" );
		check.Equal( 0, CircuitVoiceCommands.Count( "" ), "empty configuration exposes no commands" );
		check.Equal( 0, CircuitVoiceCommands.Match( "", "anything" ), "empty configuration cannot match" );
		check.True( CircuitVoiceCommands.Valid( new string( 'a', 32 ) ), "32 characters fit one phrase" );
		var firstSeven = new[] { 'a', 'b', 'c', 'd', 'e', 'f', 'g' }.Select( ch => new string( ch, 32 ) );
		var full = string.Join( ",", firstSeven ) + "," + new string( 'h', 25 );
		check.True( full.Length == 256 && CircuitVoiceCommands.Valid( full ), "total configuration fits exactly at 256 characters" );
		foreach ( var invalid in new[] { eight + "\nnine", "open hatch, OPEN   HATCH", "yes,,no", "yes,", ",yes",
			"yes!", "caf\u00e9", "yes\u0000", new string( 'a', 33 ), full + "h" } )
		{
			check.True( !CircuitVoiceCommands.Valid( invalid ), "malformed or oversized configuration rejected" );
			check.Equal( 0, CircuitVoiceCommands.Match( invalid, "yes" ), "invalid configuration cannot partially activate" );
			check.True( !CircuitVoiceCommands.Contains( invalid, 1 ), "invalid configuration exposes no permitted ordinal" );
		}
		return check.Result();
	}
}
