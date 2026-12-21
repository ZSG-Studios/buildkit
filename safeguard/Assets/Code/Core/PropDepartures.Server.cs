using System.Collections.Generic;
using System.Linq;

namespace Buildkit.Safeguard;

/// <summary>Repeated leave notifications never extend a pending deadline.</summary>
public sealed class PropDepartures
{
	private readonly Dictionary<long, double> deadlines = new();
	public void Leave( long id, double now, int grace ) => deadlines.TryAdd( id, now + grace );
	public void Join( long id ) => deadlines.Remove( id );
	public bool Offline( long id ) => deadlines.ContainsKey( id );
	public bool Due( long id, double now ) => deadlines.TryGetValue( id, out var at ) && now >= at;
	public void ForgetUnused( HashSet<long> owners )
	{
		foreach ( var id in deadlines.Keys.Where( id => !owners.Contains( id ) ).ToArray() )
			deadlines.Remove( id );
	}
}
