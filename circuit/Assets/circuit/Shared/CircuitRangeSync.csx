/// <summary>
/// How far a part reaches, for the range guides. A wired Range and the server's limits are only
/// known on the host, so the host publishes each part's reach for everyone else to draw.
/// </summary>
public static class CircuitRangeSync
{
	/// <summary>The reach as this machine computes it. Only the host's answer is complete.</summary>
	public static float Local( CircuitComponent part )
	{
		if ( part is CircuitRanger ranger ) return ranger.Reach;
		if ( part is CircuitForcer forcer ) return forcer.Reach;
		if ( part is CircuitWeldLatch latch ) return CircuitPhysics.Range( latch.Range );
		if ( part is CircuitTargetFinder finder ) return finder.Reach;
		if ( part is CircuitZone zone ) return zone.Reach;
		if ( part is CircuitMagnet magnet ) return magnet.Reach;
		if ( part is CircuitDataSocket socket ) return socket.Range;
		if ( part is CircuitLamp lamp ) return lamp.Radius;
		return 0;
	}

	/// <summary>Host: publishes every live part's reach. Only a changed value is sent.</summary>
	public static void Publish()
	{
		foreach ( var part in CircuitSystem.State().Live )
		{
			if ( !part.IsValid() ) continue;
			var reach = Local( part );
			if ( part.GuideReach != reach ) part.GuideReach = reach;
		}
	}
}
