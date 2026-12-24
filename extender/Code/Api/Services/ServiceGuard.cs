using System;
using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;


/// <summary>Host check and rate limits shared by the services.</summary>
internal static class ServiceGuard
{
	public const string Off = "This game has switched this off.";
	public const string NotHost = "Only the host can do this.";
	public const string TooFast = "Too many calls. Try again shortly.";

	// Replaceable so tests run without an engine.
	internal static Func<bool> IsHost = () => Networking.IsHost;
	internal static Func<double> Now = () => RealTime.Now;
	internal static Action<string> Info = message => new Sandbox.Diagnostics.Logger( "Extender" ).Info( message );

	internal static readonly Limiter Limits = new();
}

/// <summary>
/// Sliding one minute windows.
/// </summary>
internal sealed class Limiter
{
	private readonly Dictionary<string, Queue<double>> _calls = new();
	private readonly object _lock = new();

	/// <summary>
	/// Count one call. Each operation has a limit per addon and one shared by all addons.
	/// </summary>
	public bool Take( string operation, string addon, int perAddon, int shared )
	{
		lock ( _lock )
		{
			var now = ServiceGuard.Now();

			var all = Window( operation, now );
			if ( all.Count >= shared ) return false;

			var own = Window( $"{operation}/{addon}", now );
			if ( own.Count >= perAddon ) return false;

			all.Enqueue( now );
			own.Enqueue( now );
			return true;
		}
	}

	private Queue<double> Window( string key, double now )
	{
		if ( !_calls.TryGetValue( key, out var calls ) ) _calls[key] = calls = new Queue<double>();
		while ( calls.Count > 0 && now - calls.Peek() >= 60 ) calls.Dequeue();
		return calls;
	}

	public void Clear()
	{
		lock ( _lock ) _calls.Clear();
	}
}
