/// <summary>Whether this player hears Speakers talk. Kept on their own machine.</summary>
public static class CircuitSpeechMute
{
	public const string File = "circuit/speech_mute.txt";
	// Script statics must be readonly, so the loaded choice lives in a one-item holder.
	static readonly List<bool> loaded = new();

	public static bool Muted()
	{
		if ( loaded.Count == 0 ) loaded.Add( FileSystem.Data.FileExists( File ) && FileSystem.Data.ReadAllText( File ) == "1" );
		return loaded[0];
	}

	public static void SetMuted( bool muted )
	{
		loaded.Clear();
		loaded.Add( muted );
		FileSystem.Data.CreateDirectory( "circuit" );
		FileSystem.Data.WriteAllText( File, muted ? "1" : "0" );
	}
}

/// <summary>
/// Another way to say a line on this machine, such as real text to speech in a game that has it. An adapter
/// script registers a <see cref="CircuitSpeechSpeaker"/>; with none, or when it returns nothing, the shipped clips are used.
/// </summary>
public sealed class CircuitSpeechLine
{
	public string Text { get; set; }
	public int Voice { get; set; }
	public float Rate { get; set; }
	public float Volume { get; set; }
}

public class CircuitSpeechSpeaker
{
	public virtual SoundHandle Say( CircuitSpeechLine line ) => null;
}

public static class CircuitSpeechBackend
{
	// One slot. An object, not a delegate: a script reload would leave a stored delegate dead.
	static readonly List<CircuitSpeechSpeaker> speakers = new();

	public static void Use( CircuitSpeechSpeaker speaker ) { speakers.Clear(); speakers.Add( speaker ); }
	public static void Clear() => speakers.Clear();
	public static SoundHandle Say( CircuitSpeechLine line ) => speakers.Count == 0 ? null : speakers[0].Say( line );
}

/// <summary>
/// Says one line on this machine. A word's clips are started together with exact delays, so they
/// join without gaps; the next word is queued shortly before the current one ends.
/// </summary>
public sealed class CircuitSpeechPlayer
{
	/// <summary>Low, normal and high voices are the same clips at these playback pitches.</summary>
	public static float VoicePitch( int voice ) => voice <= 0 ? 0.84f : voice >= 2 ? 1.2f : 1f;

	/// <summary>The most lines this machine says at once; later ones are dropped.</summary>
	public const int MaxTalking = 4;
	static readonly List<CircuitSpeechPlayer> talking = new();

	readonly List<SoundHandle> playing = new();
	readonly List<SoundFile> files = new();
	readonly List<float> lengths = new();
	List<string> words;
	int next;
	float pitch = 1;
	float rate = 1;
	float level = 1;
	double due;
	double deadline;

	public bool Speaking => words is not null;

	/// <summary>Clips started for the current or last line.</summary>
	public int Clips { get; set; }

	public void Speak( string text, int voice, float speed, float volume )
	{
		Stop();
		Clips = 0;
		if ( CircuitSpeechMute.Muted() ) return;
		var found = CircuitSpeechPlan.Words( text );
		if ( found.Count == 0 ) return;
		talking.RemoveAll( x => !x.Speaking );
		if ( talking.Count >= MaxTalking ) return;
		talking.Add( this );
		words = found;
		next = 0;
		pitch = VoicePitch( voice );
		rate = Math.Clamp( speed, 0.6f, 1.6f );
		level = Math.Clamp( volume, 0, 1 );
		due = Time.NowDouble;
		deadline = due + 3;

		var native = CircuitSpeechBackend.Say( new CircuitSpeechLine { Text = CircuitSpeechPlan.Clean( text ), Voice = voice, Rate = rate, Volume = level } );
		if ( !native.IsValid() ) return;
		// It plays the whole line itself: track that one sound and start no clips.
		native.SpacialBlend = 1;
		playing.Add( native );
		next = words.Count;
	}

	public void Update( Vector3 position )
	{
		for ( var i = playing.Count - 1; i >= 0; i-- )
		{
			if ( playing[i].IsValid() && !playing[i].IsStopped ) playing[i].Position = position;
			else playing.RemoveAt( i );
		}

		if ( words is null ) return;
		var now = Time.NowDouble;
		if ( next >= words.Count )
		{
			if ( now >= due && playing.Count == 0 ) words = null;
			return;
		}

		if ( now < due - 0.15 ) return;
		var word = words[next];
		if ( word == "," || word == "." )
		{
			due = Math.Max( due, now ) + (word == "," ? 0.18 : 0.34) / rate;
			next++;
			return;
		}

		// A clip's delay is only kept once it can play. Its length comes from the table: SoundFile.Duration stays
		// 0 for a sound preloaded before its data arrived.
		files.Clear();
		lengths.Clear();
		var ready = true;
		foreach ( var name in word.Split( ' ' ) )
		{
			var file = SoundFile.Load( "circuit/speech/" + name + ".vsnd" );
			if ( file is null ) continue;
			if ( !file.IsValidForPlayback ) { file.Preload(); ready = false; }
			files.Add( file );
			lengths.Add( CircuitSpeechPlan.Seconds( name ) );
		}

		if ( !ready && now < deadline ) return;
		var start = Math.Max( due, now + 0.02 );
		for ( var i = 0; i < files.Count; i++ )
		{
			var file = files[i];
			if ( !file.IsValidForPlayback ) continue;
			var handle = Sound.PlayFile( file, level, pitch, (float)(start - now) );
			if ( handle.IsValid() )
			{
				handle.Position = position;
				handle.SpacialBlend = 1;
				playing.Add( handle );
				Clips++;
			}

			start += lengths[i] / pitch;
		}

		due = start + 0.07 / rate;
		deadline = now + 3;
		next++;
	}

	public void Stop()
	{
		foreach ( var handle in playing )
			if ( handle.IsValid() ) handle.Stop();
		playing.Clear();
		words = null;
		talking.Remove( this );
	}
}
