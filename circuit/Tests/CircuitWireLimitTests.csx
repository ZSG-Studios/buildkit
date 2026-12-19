/// <summary>
/// The per-component wire limit from CircuitPolicy: new wires stop at the limit, replacing an
/// existing wire still works.
/// </summary>
public static class CircuitWireLimitTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var limit = policy.MaxWiresPerComponent;
		try
		{
			policy.MaxWiresPerComponent = 1;
			var source = rig.Spawn( "gate.add" );
			var target = rig.Spawn( "gate.add" );

			check.True( rig.Wire( source, "Out", target, "A" ) is null, "first wire fits" );
			check.Equal( "circuit.refuse.too_many_wires", rig.Wire( source, "Out", target, "B" ), "second wire is over the limit" );
			check.True( target.WireInto( "B" ) is null, "the refused wire wasn't made" );
			check.True( rig.Wire( source, "Out", target, "A" ) is null, "replacing a wire at the limit still works" );
			check.Equal( 1, target.Wires.Count, "one wire" );
			check.Equal( "circuit.refuse.too_many_wires", CircuitWiring.Check( source, "Out", target, "B" ), "Check reports the same" );
			check.True( CircuitWiring.Check( source, "Out", target, "A" ) is null, "Check allows a replacement" );
		}
		finally
		{
			policy.MaxWiresPerComponent = limit;
			rig.Dispose();
		}

		return check.Result();
	}
}
