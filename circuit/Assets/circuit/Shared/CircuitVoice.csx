/// <summary>Host-only request routing. A Wire edge cannot grant microphone or playback consent.</summary>
public sealed class CircuitVoice
{
	static readonly CircuitVoice hooks = new();
	public static CircuitVoice Hooks() => hooks;
	public System.Action<CircuitComponent, string> Request { get; set; }
	public System.Action<CircuitComponent> Forget { get; set; }
}
