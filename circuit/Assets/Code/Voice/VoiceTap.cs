using System;
using Sandbox.Audio;

namespace Buildkit.Circuit.Voice;

/// <summary>Only attached to a private local Voice child mixer during a consented take.</summary>
internal sealed class VoiceTap : AudioProcessor
{
	internal const int Rate = 8000;
	internal const int Capacity = Rate * 5;
	readonly byte[] samples = new byte[Capacity];
	readonly object sync = new();
	int count, phase, accumulated;
	float sum;
	bool closed;
	internal volatile bool Armed;

	protected override void ProcessSingleChannel( AudioChannel channel, Span<float> input )
	{
		if ( channel.Get() == 0 )
		{
			lock ( sync )
			{
				if ( !closed && Armed ) Push( input );
			}
		}

		// The tap must never produce an audible local echo.
		input.Clear();
	}

	void Push( Span<float> input )
	{
		// The engine mixes at a fixed 44.1 kHz. Keep fractional phase between blocks.
		foreach ( var value in input )
		{
			if ( count == Capacity ) break;
			sum += float.IsFinite( value ) ? value : 0;
			accumulated++;
			phase += Rate;
			if ( phase < 44100 ) continue;
			phase -= 44100;
			samples[count++] = (byte)Math.Clamp( 128 + MathF.Round( 127 * sum / accumulated ), 0, 255 );
			sum = 0;
			accumulated = 0;
		}
	}

	internal byte[] Finish( bool keep )
	{
		lock ( sync )
		{
			closed = true;
			var data = keep && count > 0 ? samples.AsSpan( 0, count ).ToArray() : null;
			Array.Clear( samples );
			count = 0;
			sum = 0;
			return data;
		}
	}
}
