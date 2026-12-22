using System;
using Sandbox.Speech;

namespace Buildkit.Circuit.Voice;

internal sealed class VoiceChoice : IDisposable
{
	volatile int result;
	bool started;
	internal int Result => result;

	internal static string[] Parse( string grammar )
	{
		if ( string.IsNullOrEmpty( grammar ) || grammar.Length > 256 ) return null;
		var options = grammar.Split( ',' );
		if ( options.Length > 8 ) return null;
		for ( int i = 0; i < options.Length; i++ )
		{
			var phrase = options[i].Trim( ' ' );
			if ( phrase.Length is 0 or > 32 ) return null;
			for ( int j = 0; j < phrase.Length; j++ )
			{
				var c = phrase[j];
				if ( char.IsAsciiLetterOrDigit( c ) || c == ' ' ) continue;
				if ( (c != '-' && c != '\'') || j == 0 || j == phrase.Length - 1 ||
					!char.IsAsciiLetterOrDigit( phrase[j - 1] ) || !char.IsAsciiLetterOrDigit( phrase[j + 1] ) ) return null;
			}
			options[i] = string.Join( " ", phrase.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) );
			for ( int j = 0; j < i; j++ )
				if ( string.Equals( options[i], options[j], StringComparison.OrdinalIgnoreCase ) ) return null;
		}
		return options;
	}

	internal bool Start( string[] choices )
	{
		// An empty list would select open dictation. Never pass one to the engine.
		if ( choices is null || choices.Length == 0 || Recognition.IsListening || !Recognition.IsSupported ) return false;
		started = true;
		Recognition.Start( response =>
		{
			int index = -1;
			if ( response.Success && response.Confidence >= 0.7f )
			{
				for ( int i = 0; i < choices.Length; i++ )
					if ( string.Equals( choices[i], response.Text, StringComparison.OrdinalIgnoreCase ) ) index = i + 1;
			}
			// This result belongs to one isolated request even if it arrives after cancellation.
			result = index;
		}, choices );
		return true;
	}

	public void Dispose()
	{
		if ( started && result == 0 ) Recognition.Stop();
		started = false;
	}
}
