/// <summary>
/// Wire liveness by format: a data wire (format 1) is live on its source alone — no link involved;
/// a legacy wire (format 0) needs its pair, and stops counting as live as soon as that pair is
/// destroyed, not only once the frame ends (undo destroys it that way).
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
			check.Equal( 1, wire.Format, "and it is data: no link to lose" );
			check.True( wire.Link is null && wire.IsLive, "a data wire is live with a null link" );

			// A legacy wire rides its pair: gone pair, dead wire, the same frame.
			var standIn = rig.Object( "circuit_test_legacy_pair" );
			wire.Format = 0;
			wire.Link = standIn;
			check.True( wire.IsLive, "a legacy wire with its pair is live" );

			standIn.Destroy();
			check.True( wire.Link.IsValid(), "a destroyed link still reads as valid this frame" );
			check.True( !wire.IsLive, "but the legacy wire is no longer live" );

			// So is one whose source was destroyed this frame (a data wire too).
			wire.Format = 1;
			wire.Link = null;
			check.True( wire.IsLive, "data again" );
			a.GameObject.Destroy();
			check.True( wire.Source.IsValid(), "a destroyed source still reads as valid this frame" );
			check.True( !wire.IsLive, "but the wire is no longer live" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
