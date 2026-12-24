/// <summary>Player-facing families. Each placement record still has its own typed port contract.</summary>
public static class CircuitMenu
{
	public static string Family( string id )
	{
		var family = DefaultFamily( id );
		if ( !CircuitCatalog.IsExcluded( family ) ) return family;
		// Keep allowed modes reachable when their usual menu row is vetoed.
		foreach ( var entry in CircuitCatalog.All() )
			if ( DefaultFamily( entry.Id ) == family ) return entry.Id;
		return family;
	}

	static string DefaultFamily( string id )
	{
		switch ( id )
		{
			case "input.numpad_output": return "input.numpad";
			case "comms.socket": return "comms.plug";
			case "sensor.gyroscope":
			case "sensor.speedometer": return "sensor.gps";
			case "display.indicator": return "display.lamp";
			case "output.voice_speaker": return "display.sound_emitter";
			case "display.gauge":
			case "display.progress":
			case "display.graph":
			case "display.monitor":
			case "display.digital_screen":
			case "display.console_screen": return "display.text_screen";
			default: return id;
		}
	}

	public static bool Visible( string id ) => !CircuitCatalog.IsExcluded( id ) && !CircuitVoice.Disabled( id ) && id != "chip" && id != "control.fading_door" && id == Family( id );

	public static string Mode( string id )
	{
		switch ( id )
		{
			case "input.numpad": return "#circuit.mode.listen";
			case "input.numpad_output": return "#circuit.mode.send";
			case "comms.plug": return "#circuit.mode.plug";
			case "comms.socket": return "#circuit.mode.socket";
			case "display.sound_emitter": return "#circuit.mode.sound_mode";
			case "output.voice_speaker": return "#circuit.mode.voice";
			case "display.text_screen": return "#circuit.mode.text";
			case "display.console_screen": return "#circuit.mode.console";
			case "display.digital_screen": return "#circuit.mode.digital";
			case "display.monitor": return "#circuit.mode.monitor";
			case "display.gauge":
			case "display.graph":
			case "display.progress": return CircuitCatalog.Find( id )?.Title;
			default: return null;
		}
	}
}
