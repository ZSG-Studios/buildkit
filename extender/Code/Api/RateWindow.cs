using System;
using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// A sliding one minute window of calls.
/// </summary>
internal sealed class RateWindow
{
	// Replaceable so tests run without an engine.
	internal Func<double> Now = () => RealTime.Now;

	private readonly Queue<double> _calls = new();
	private readonly int _perMinute;

	internal RateWindow( int perMinute ) => _perMinute = perMinute;

	internal bool Take()
	{
		var now = Now();
		while ( _calls.Count > 0 && now - _calls.Peek() >= 60 ) _calls.Dequeue();
		if ( _calls.Count >= _perMinute ) return false;

		_calls.Enqueue( now );
		return true;
	}
}
