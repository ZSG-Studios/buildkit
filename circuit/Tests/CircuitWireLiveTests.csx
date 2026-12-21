/// <summary>
/// Wire liveness by format: a data wire (format 1) is live on its source alone — no link involved;
/// a format-0 wire is never live even when its original pair still exists.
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

			// A linked wire is never a valid format-1 data wire.
			var standIn = rig.Object( "circuit_test_legacy_pair" );
			wire.Format = 0;
			wire.Link = standIn;
			check.True( !wire.IsLive, "legacy pair does not make an unsupported wire live" );

			// A data wire stops as soon as its source is destroyed.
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
