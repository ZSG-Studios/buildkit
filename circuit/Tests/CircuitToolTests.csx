/// <summary>
/// Tool choices: the spawn tool offers the whole catalogue, the gate tool only gates, choosing
/// clears copied settings, and each tool keeps its class name.
/// </summary>
public static class CircuitToolTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var holder = rig.Object( "circuit_test_tools" );
			holder.Enabled = false;

			var spawn = holder.AddComponent<CircuitSpawnTool>( false );
			check.True( !spawn.GatesOnly, "spawn tool isn't limited to gates" );
			check.Equal( CircuitCatalog.All().Count, spawn.Choices.Count(), "spawn tool offers the whole catalogue" );
			check.True( spawn.Offers( "gate.add" ), "offers a gate" );
			check.True( !spawn.Offers( "gate.nope" ) && !spawn.Offers( null ), "doesn't offer unknown ids" );
			check.Equal( "gate.add", spawn.Chosen?.Id, "starts on add" );

			spawn.Settings = "{}";
			spawn.Choose( "gate.timer" );
			check.Equal( "gate.timer", spawn.Entry, "choose switches entry" );
			check.True( spawn.Settings is null, "choosing a different entry drops copied settings" );
			spawn.Settings = "{}";
			spawn.Choose( "gate.timer" );
			check.Equal( "{}", spawn.Settings, "choosing the same entry keeps them" );
			spawn.Choose( "gate.nope" );
			check.Equal( "gate.timer", spawn.Entry, "an unknown id is ignored" );
			spawn.Entry = "gate.nope";
			check.True( spawn.Chosen is null, "an unknown entry chooses nothing" );

			var gate = holder.AddComponent<CircuitGateTool>( false );
			check.True( gate.GatesOnly, "gate tool is limited to gates" );
			check.True( gate.Choices.All( x => x.IsGate ), "gate tool offers only gates" );
			check.Equal( CircuitCatalog.Gates().Count(), gate.Choices.Count(), "and all of them" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
