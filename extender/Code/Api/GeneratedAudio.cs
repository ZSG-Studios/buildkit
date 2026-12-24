using System;
using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Sounds made from data an addon generated or loaded. Play the returned file with Sound.PlayFile.
/// Everything here is local to this machine. A dedicated server has no sound and returns null.
/// </summary>
public static class GeneratedAudio
{
	public const int MaxBytes = 8 * 1024 * 1024;
	public const int MaxSounds = 256;
	public const int MaxFeeds = 16;

	internal static readonly AudioRegistry Registry = new();

	/// <summary>Uncompressed samples. The same id again replaces the earlier sound.</summary>
	public static SoundFile FromPcm( string id, byte[] data, int rate, int channels = 1, int bits = 16, bool loop = false )
	{
		Registry.CheckFormat( rate, channels );
		if ( bits is not (8 or 16) ) throw new ArgumentException( "Bits must be 8 or 16." );

		return SoundFile.FromPcm( Registry.Name( id, data ), data, new SoundFile.PcmOptions { Channels = channels, Rate = (uint)rate, Bits = bits, Loop = loop } );
	}

	public static SoundFile FromWav( string id, byte[] data, bool loop = false ) =>
		SoundFile.FromWav( Registry.Name( id, data ), data, new SoundFile.LoadOptions { Loop = loop } );

	public static SoundFile FromMp3( string id, byte[] data, bool loop = false ) =>
		SoundFile.FromMp3( Registry.Name( id, data ), data, new SoundFile.LoadOptions { Loop = loop } );

	public static SoundFile FromOgg( string id, byte[] data, bool loop = false ) =>
		SoundFile.FromOgg( Registry.Name( id, data ), data, new SoundFile.LoadOptions { Loop = loop } );

	/// <summary>A sound you keep writing 16 bit samples into, such as a synthesizer. Dispose it when done.</summary>
	public static AudioFeed CreateFeed( string id, int rate = 44100, int channels = 1 )
	{
		ExtenderIds.RequireId( id );
		Registry.CheckFormat( rate, channels );

		return Registry.Open( id, rate, channels );
	}

}

internal sealed class AudioRegistry
{
	private readonly HashSet<string> _sounds = new();
	private readonly Dictionary<string, AudioFeed> _feeds = new();

	internal AudioRegistry() { }

	// The same id replaces its old feed, so one a script dropped cannot stay counted.
	internal AudioFeed Open( string id, int rate, int channels )
	{
		if ( _feeds.TryGetValue( id, out var old ) ) old.Dispose();
		if ( _feeds.Count >= GeneratedAudio.MaxFeeds )
			throw new InvalidOperationException( $"Too many audio feeds are open ({GeneratedAudio.MaxFeeds})." );

		return _feeds[id] = new AudioFeed( id, new SoundStream( rate, channels ) );
	}

	internal void Closed( string id, AudioFeed feed )
	{
		if ( _feeds.TryGetValue( id, out var current ) && current == feed ) _feeds.Remove( id );
	}

	internal void CheckFormat( int rate, int channels )
	{
		if ( rate is < 8000 or > 48000 ) throw new ArgumentException( "The sample rate must be 8000 to 48000." );
		if ( channels is not (1 or 2) ) throw new ArgumentException( "Channels must be 1 or 2." );
	}

	internal string Name( string id, byte[] data )
	{
		ExtenderIds.RequireId( id );
		if ( data is null || data.Length == 0 ) throw new ArgumentException( "There is no sound data." );
		if ( data.Length > GeneratedAudio.MaxBytes ) throw new ArgumentException( $"A sound takes at most {GeneratedAudio.MaxBytes} bytes." );

		if ( !_sounds.Contains( id ) )
		{
			if ( _sounds.Count >= GeneratedAudio.MaxSounds )
				throw new InvalidOperationException( $"Too many generated sounds ({GeneratedAudio.MaxSounds})." );
			_sounds.Add( id );
		}

		return $"extender/{id}";
	}
}

public sealed class AudioFeed : IDisposable
{
	private SoundStream _stream;

	private readonly string _id;

	internal AudioFeed( string id, SoundStream stream )
	{
		_id = id;
		_stream = stream;
	}

	/// <summary>How many samples Write can take now.</summary>
	public int Free => _stream?.MaxWriteSampleCount ?? 0;

	public int Queued => _stream?.QueuedSampleCount ?? 0;

	public void Write( short[] samples )
	{
		if ( samples is null || _stream is null ) return;
		_stream.WriteData( samples );
	}

	public SoundHandle Play( float volume = 1f ) => _stream?.Play( volume );

	public void Dispose()
	{
		if ( _stream is null ) return;
		_stream.Dispose();
		_stream = null;
		GeneratedAudio.Registry.Closed( _id, this );
	}
}
