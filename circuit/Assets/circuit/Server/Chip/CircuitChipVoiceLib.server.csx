/// <summary>Read the microphone pulse only. Control requests pass through ordinary Wire outputs.</summary>
public static class CircuitChipVoiceLib
{
	public static void Register( CircuitChipFunctions t )
	{
		t.Method( "e", "voiceCommand", "", "n", ( r, a ) => (double)Command( r, a ), 5 );
		t.Method( "e", "voiceMatched", "", "n", ( r, a ) => CircuitChipValues.Bool( Command( r, a ) > 0 ), 5 );
		t.Method( "e", "voiceMatched", "n", "n", ( r, a ) =>
		{
			var index = (double)a[1];
			return CircuitChipValues.Bool( index >= 1 && index <= CircuitVoiceCommands.MaxCommands && Command( r, a ) == index );
		}, 5 );
	}

	static int Command( CircuitChipRuntime runtime, object[] args )
	{
		var entity = args[0] as GameObject;
		if ( !entity.IsValid() || entity.IsDestroyed || entity.Scene != Game.ActiveScene ) return 0;
		var mic = entity.GetComponent<CircuitMicrophone>();
		if ( !mic.IsValid() || !mic.Matched || !CircuitVoiceCommands.Current( runtime.Chip, mic ) ||
			!CircuitSystem.State().Live.Contains( mic ) ) return 0;
		// Match already validated the configured index. Polling chips need no list allocation.
		return mic.Command;
	}
}
