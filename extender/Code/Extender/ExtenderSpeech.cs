using Buildkit.Extender;
using Sandbox.Speech;

/// <summary>
/// Reads text aloud with the player's own system voices. Every client hears only what its own machine calls, so
/// send the text to each client yourself (TextToSpeech.Say does that for you).
/// The player's speech volume and a limit of lines per minute apply to every call.
/// </summary>
public static class ExtenderSpeech
{
	public const int MaxLength = 160;

	public const int PerMinute = 40;

	private static readonly RateWindow _spoken = new( PerMinute );

	/// <summary>
	/// Speaks at a world position and returns the sound, or null when nothing can be spoken here: no text, a
	/// dedicated server, no system voice, a muted player or too many lines this minute. Voice 0 is low, 1 the
	/// system default, 2 high.
	/// </summary>
	public static SoundHandle Speak( string text, int voice, float rate, float volume, Vector3 position )
	{
		if ( Application.IsDedicatedServer || string.IsNullOrWhiteSpace( text ) ) return null;
		if ( text.Length > MaxLength ) text = text.Substring( 0, MaxLength );

		var heard = volume.Clamp( 0f, 1f ) * TextToSpeech.LocalVolume.Clamp( 0f, 1f );
		if ( heard <= 0f || !_spoken.Take() ) return null;

		try
		{
			using var speech = new Synthesizer();
			if ( speech.InstalledVoices.Count == 0 ) return null;
			if ( voice == 0 ) speech.TrySetVoice( "Male", null );
			if ( voice == 2 ) speech.TrySetVoice( "Female", null );

			// The system's rate runs from -10 to 10, with 0 as normal.
			var sound = speech.WithRate( ((rate.Clamp( 0.6f, 1.6f ) - 1f) * 10f).FloorToInt() ).WithText( text ).Play();
			if ( !sound.IsValid() ) return null;

			sound.Position = position;
			sound.Volume = heard;
			return sound;
		}
		catch ( System.Exception e )
		{
			Log.Warning( $"Speech failed: {e.Message}" );
			return null;
		}
	}
}
