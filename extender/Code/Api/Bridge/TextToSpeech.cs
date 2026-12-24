using Sandbox;

namespace Buildkit.Extender;

/// <summary>Text read aloud at a place in the world, heard by everyone, sent by the host.</summary>
public static class TextToSpeech
{
	public const int PerMinute = 20;

	// Each machine also limits what it says.
	private static readonly RateWindow _received = new( PerMinute * 2 );

	/// <summary>Each player's own volume for spoken text. 0 mutes it.</summary>
	[ConVar( "extender_speech_volume", ConVarFlags.Saved | ConVarFlags.Protected )]
	internal static float LocalVolume { get; set; } = 1f;

	/// <summary>
	/// Host only. Voice 0 is low, 1 the system default, 2 high. Returns false when this machine is not the host,
	/// the text is empty, or the addon spoke too often this minute.
	/// </summary>
	public static bool Say( string addon, string text, Vector3 position, int voice = 1, float rate = 1f, float volume = 1f )
	{
		var send = HostSend.Gate.Allow( "speech", addon, text, ExtenderSpeech.MaxLength, PerMinute );
		if ( send is null ) return false;

		Hear( send, position, voice, rate, volume );
		return true;
	}

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Reliable )]
	private static void Hear( string text, Vector3 position, int voice, float rate, float volume )
	{
		if ( !HostOptions.Speech || !_received.Take() ) return;

		ExtenderSpeech.Speak( text, voice, rate, volume, position );
	}
}
