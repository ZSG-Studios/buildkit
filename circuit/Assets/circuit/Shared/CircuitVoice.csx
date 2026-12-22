/// <summary>Host-only request routing. A Wire edge cannot grant microphone or playback consent.</summary>
public sealed class CircuitVoice
{
	// Retain saved components and their ports while Workshop scripts lack capture support.
	public const bool Pending = true;
	public static bool Disabled( string id ) => Pending &&
		(id == "input.microphone" || id == "output.voice_speaker" || id == "gate.voice_command");

	static readonly CircuitVoice hooks = new();
	public static CircuitVoice Hooks() => hooks;
	public System.Action<CircuitComponent, string> Request { get; set; }
	public System.Action<CircuitComponent> Forget { get; set; }
}
