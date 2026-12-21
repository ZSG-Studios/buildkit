/// <summary>Player-facing families. Each placement record still has its own typed port contract.</summary>
public static class CircuitMenu
{
	public static string Family( string id )
	{
		switch ( id )
		{
			case "input.numpad_output": return "input.numpad";
			case "comms.socket": return "comms.plug";
			case "sensor.gyroscope":
			case "sensor.speedometer": return "sensor.gps";
			case "display.indicator": return "display.lamp";
			case "display.gauge":
			case "display.progress":
			case "display.graph":
			case "display.monitor":
			case "display.digital_screen":
			case "display.console_screen": return "display.text_screen";
			default: return id;
		}
	}

	public static bool Visible( string id ) => id != "chip" && id != "control.fading_door" && id == Family( id );

	public static string Mode( string id )
	{
		switch ( id )
		{
			case "input.numpad": return "#circuit.mode.listen";
			case "input.numpad_output": return "#circuit.mode.send";
			case "comms.plug": return "#circuit.mode.plug";
			case "comms.socket": return "#circuit.mode.socket";
			case "display.text_screen": return "#circuit.mode.text";
			case "display.console_screen": return "#circuit.mode.console";
			case "display.digital_screen": return "#circuit.mode.digital";
			case "display.monitor": return "#circuit.mode.monitor";
			case "display.gauge":
			case "display.graph":
			case "display.progress": return CircuitCatalog.Find( id ).Title;
			default: return null;
		}
	}
}
