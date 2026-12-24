/// <summary>The command gate receives configured ordinal pulses from an authorized microphone.</summary>
public static class CircuitVoiceGateTests
{
	public static string Run()
	{
		var owner = Connection.Local;
		if ( !Networking.IsHost || owner is null || Connection.All.Count() != 1 )
			return "Requires a disposable solo host for the synthetic voice gate.";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var hooks = CircuitVoice.Hooks();
		var stand = new CircuitVoiceStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			stand.ForgetRule = part => { };
			var mic = (CircuitMicrophone)rig.Spawn( "input.microphone" );
			var wrong = (CircuitMicrophone)rig.Spawn( "input.microphone", Vector3.Forward * 16 );
			var gate = rig.Spawn( "gate.voice_command", Vector3.Forward * 32 );
			Ownable.Set( mic.GameObject, owner );
			Ownable.Set( wrong.GameObject, owner );
			Ownable.Set( gate.GameObject, owner );
			mic.Commands = "open hatch, lights on";
			wrong.Commands = mic.Commands;
			check.Equal( null, rig.Wire( mic, "Source", gate, "Mic" ), "configure the exact Entity source" );
			rig.Feed( gate, "Phrase", "OPEN HATCH" );
			rig.Feed( gate, "Enable", true );
			rig.Run( 2, 0.02f );

			check.True( !mic.Match( 1 ), "idle microphone cannot emit a command" );
			var originalSerial = mic.MatchSerial;
			mic.Report( true, false );
			check.True( !mic.Match( 1 ) && mic.MatchSerial == originalSerial && !mic.Matched && mic.Command == 0,
				"recording without Listen consent cannot emit a command or advance its serial" );
			mic.Report( false, false, true );
			wrong.Report( false, false, true );
			foreach ( var ordinal in new[] { -1, 0, 3, 9 } )
				check.True( !mic.Match( ordinal ), "invalid or unconfigured ordinal " + ordinal );
			check.True( wrong.Match( 1 ), "other microphone generates a real synthetic pulse" );
			rig.Run( 1, 0.02f );
			check.True( !CircuitTestRig.Bool( gate, "Matched" ), "gate ignores a valid pulse from a different microphone" );

			check.True( mic.Match( 2 ), "configured but different ordinal generates a pulse" );
			rig.Run( 1, 0.02f );
			check.True( !CircuitTestRig.Bool( gate, "Matched" ), "gate rejects a different configured phrase" );
			rig.Run( 12, 0.02f );
			check.True( mic.Match( 1 ), "authorized microphone publishes the configured ordinal" );
			rig.Run( 1, 0.02f );
			check.True( CircuitTestRig.Bool( mic, "Matched" ) && CircuitTestRig.Number( mic, "Command" ) == 1 &&
				CircuitTestRig.Bool( gate, "Matched" ), "only the configured ordinal drives the gate" );
			rig.Feed( gate, "Enable", false );
			rig.Run( 1, 0.02f );
			check.True( !CircuitTestRig.Bool( gate, "Matched" ), "disable clears an active command" );
			rig.Feed( gate, "Enable", true );
			rig.Run( 1, 0.02f );
			check.True( CircuitTestRig.Bool( mic, "Matched" ) && !CircuitTestRig.Bool( gate, "Matched" ),
				"re-enabling cannot replay a pulse the gate already consumed, even while the microphone pulse is still live" );
			rig.Run( 12, 0.02f );
			check.True( !CircuitTestRig.Bool( mic, "Matched" ) && CircuitTestRig.Number( mic, "Command" ) == 0 &&
				!CircuitTestRig.Bool( gate, "Matched" ), "an expired command does not replay on re-enable" );

			check.True( mic.Match( 1 ), "a new live pulse is possible after expiry" );
			mic.Commands = "open hatch, OPEN  HATCH";
			rig.Run( 1, 0.02f );
			check.True( !mic.Match( 1 ) && !CircuitTestRig.Bool( mic, "Matched" ) &&
				!CircuitTestRig.Bool( gate, "Matched" ), "invalid duplicate configuration clears prior pulses and rejects new ones" );

			mic.Commands = "open hatch";
			mic.Report( false, false, true );
			check.True( mic.Match( 1 ), "valid configuration restores fresh command acceptance" );
			Ownable.Set( mic.GameObject, null );
			rig.Run( 2, 0.02f );
			check.True( !CircuitTestRig.Bool( gate, "Matched" ), "an unowned source cannot drive the gate" );
			Ownable.Set( mic.GameObject, owner );
			mic.Report( false, false, true );
			check.True( mic.Match( 1 ), "fresh listening has a fresh command" );
			mic.Report( false, false, false );
			check.True( !mic.Matched && mic.Command == 0, "ending Listen clears the microphone pulse immediately" );
			rig.Run( 1, 0.02f );
			check.True( !CircuitTestRig.Bool( gate, "Matched" ), "a cancelled pulse cannot reach the gate" );
		}
		finally
		{
			try { rig.Dispose(); }
			finally
			{
				stand.ForgetRule = null;
				hooks.Host = stand.Next;
			}
		}
		return check.Result();
	}
}
