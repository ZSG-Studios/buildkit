/// <summary>Only data wires can be attached. Reject the whole list without touching any source data.</summary>
public static class CircuitMigrationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var first = rig.Spawn( "gate.negate" );
			var second = rig.Spawn( "gate.abs" );
			var target = rig.Spawn( "gate.add" );
			check.True( CircuitWireFormat.Accepts( target ), "empty device" );
			check.True( rig.Wire( first, "Out", target, "A" ) is null, "first connection" );
			check.True( rig.Wire( second, "Out", target, "B" ) is null, "second connection" );
			check.True( CircuitWireFormat.Accepts( target ), "current format" );
			var valid = target.WireInto( "A" );
			var last = target.WireInto( "B" );
			var pair = rig.Object( "unconverted_pair" );
			last.Format = 0;
			last.Link = pair;
			check.True( !CircuitWireFormat.Accepts( target ) && !last.IsLive, "legacy link cannot restore an unsupported wire" );
			check.True( target.Wires.Count == 2 && target.Wires.Contains( valid ) && target.Wires.Contains( last )
				&& valid.IsLive && last.Format == 0 && last.Link == pair && !pair.IsDestroyed, "mixed refusal leaves both entries and their objects intact" );
			last.Format = 1;
			check.True( !CircuitWireFormat.Accepts( target ) && !last.IsLive, "mixed schema refused" );
			last.Link = null;
			last.Format = 2;
			check.True( !CircuitWireFormat.Accepts( target ) && !last.IsLive, "unknown future schema refused" );
			last.Format = 1;
			check.True( CircuitWireFormat.Accepts( target ) && last.IsLive, "valid data connects normally" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
