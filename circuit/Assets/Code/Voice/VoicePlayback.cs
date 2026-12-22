using System;
using Sandbox;
using Sandbox.Audio;

namespace Buildkit.Circuit.Voice;

internal sealed class VoicePlayback : IDisposable
{
	SoundStream stream;
	short[] buffer;
	int cursor;
	internal SoundHandle Handle { get; private set; }

	internal static bool Valid( Vector3 position ) =>
		float.IsFinite( position.x ) && float.IsFinite( position.y ) && float.IsFinite( position.z );

	internal bool Start( Vector3 position, byte[] pcm )
	{
		buffer = new short[pcm.Length];
		for ( int i = 0; i < pcm.Length; i++ ) buffer[i] = (short)((pcm[i] - 128) * 256);
		stream = new SoundStream( VoiceTap.Rate, 1 );
		Handle = stream.Play();
		if ( Handle is not { IsValid: true } ) return false;
		Handle.TargetMixer = Mixer.Voice;
		Handle.ListenLocal = false;
		Handle.Position = position;
		Handle.Distance = 512;
		Handle.DistanceAttenuation = true;
		return Pump();
	}

	internal bool Pump()
	{
		if ( Handle is not { IsValid: true } ) return false;
		if ( buffer is null ) return Handle.IsPlaying;
		int count = Math.Min( 2048, Math.Min( stream.MaxWriteSampleCount, buffer.Length - cursor ) );
		if ( count <= 0 ) return true;
		var chunk = buffer.AsSpan( cursor, count );
		stream.WriteData( chunk );
		chunk.Clear();
		cursor += count;
		if ( cursor == buffer.Length )
		{
			stream.Close();
			buffer = null;
		}
		return true;
	}

	public void Dispose()
	{
		if ( buffer is not null ) Array.Clear( buffer );
		Handle?.Stop();
		stream?.Dispose();
	}
}
