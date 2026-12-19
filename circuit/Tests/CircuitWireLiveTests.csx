/// <summary>
/// A wire stops counting as live as soon as its link is destroyed, not only once the frame ends
/// (undo destroys the link that way).
/// </summary>
public static class CircuitWireLiveTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var a = rig.Spawn( "gate.add", new Vector3( 0, 0, 0 ) );
			var b = rig.Spawn( "gate.negate", new Vector3( 0, 50, 0 ) );
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired" );

			var wire = b.WireInto( "A" );
			check.True( wire is not null && wire.IsLive, "a fresh wire is live" );

			wire.Link.Destroy();
			check.True( wire.Link.IsValid(), "a destroyed link still reads as valid this frame" );
			check.True( !wire.IsLive, "but the wire is no longer live" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
