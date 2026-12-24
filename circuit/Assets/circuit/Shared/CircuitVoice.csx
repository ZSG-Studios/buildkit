/// <summary>Host-only request routing. A Wire edge cannot grant microphone or playback consent.</summary>
public class CircuitVoiceApi
{
	/// <summary>Whatever a stand-in does not override goes here; tests put the real host in.</summary>
	public CircuitVoiceApi Next { get; set; }

	public virtual void Request( CircuitComponent device, string op ) => Next?.Request( device, op );
	public virtual void Forget( CircuitComponent device ) => Next?.Forget( device );
}

public sealed class CircuitVoice
{
	/// <summary>Set by the compiled voice adapter once it is installed. Scripts alone cannot capture speech.</summary>
	public const string Installed = "Buildkit.Voice.v1.Installed";
	public static bool Available() => Game.Scripting.Globals.Get<bool>( Installed, false );

	// Saved devices still load with their ports; without an adapter they are just not offered.
	public static bool Disabled( string id ) => !Available() &&
		(id == "input.microphone" || id == "output.voice_speaker" || id == "gate.voice_command");

	static readonly CircuitVoice hooks = new();
	public static CircuitVoice Hooks() => hooks;
	public CircuitVoiceApi Host { get; set; }
	public void Request( CircuitComponent device, string op ) => Host?.Request( device, op );
	public void Forget( CircuitComponent device ) => Host?.Forget( device );
}
