/// <summary>
/// The component base: input conversion and clean-up, readers for missing ports, Describe.
/// </summary>
public static class CircuitComponentTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var add = rig.Spawn( "gate.add" );
			check.True( add.Input( "Nope" ) is null && add.Output( "Nope" ) is null, "missing ports read as null" );
			check.True( !add.Accept( "Nope", CircuitValue.Of( 1.0 ) ), "Accept ignores unknown inputs" );
			check.True( !add.Accept( "A", null ), "Accept ignores null" );
			check.True( add.Accept( "a", CircuitValue.Of( 1.0 ) ), "Accept matches ids ignoring case" );
			check.True( add.Accept( "A", CircuitValue.Of( "text" ) ), "a wrong kind still counts as a change" );
			check.Equal( 0.0, add.Input( "A" ).Number, "and arrives as the input kind's default" );
			check.Equal( CircuitType.Number, add.Input( "A" ).Type, "inputs keep their kind" );

			rig.Feed( add, "A", 1.0 );
			rig.Feed( add, "B", 2.0 );
			check.Equal( "A = 1, B = 2 → Out = 3", add.Describe(), "describe lists inputs then outputs" );
			check.True( !add.Thinks, "plain gates don't think" );
			check.True( add.WireInto( "A" ) is null, "no wire yet" );
			check.True( add.WireInto( null ) is null, "no wire for no id" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
