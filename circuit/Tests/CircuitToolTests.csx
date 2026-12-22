/// <summary>
/// Tool choices: Gate and Component divide the catalogue, choosing a new entry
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
			check.Equal( CircuitCatalog.All().Count( x => !x.IsGate ), spawn.Choices.Count(), "all non-gate components" );
			check.True( !spawn.Offers( "gate.add" ) && spawn.Offers( "chip" ), "Component offers Chip and refuses gates" );
			check.True( !spawn.Offers( "gate.nope" ) && !spawn.Offers( null ), "doesn't offer unknown ids" );
			check.Equal( "input.button", spawn.Chosen?.Id, "starts on Button" );

			spawn.Settings = "{}";
			spawn.Choose( "display.lamp" );
			check.Equal( "display.lamp", spawn.Entry, "choose switches entry" );
			check.True( spawn.Settings is null, "choosing a different entry drops copied settings" );
			spawn.Settings = "{}";
			spawn.Choose( "display.lamp" );
			check.Equal( "{}", spawn.Settings, "choosing the same entry keeps them" );
			spawn.Choose( "gate.nope" );
			check.Equal( "display.lamp", spawn.Entry, "an unknown id is ignored" );
			spawn.Entry = "gate.nope";
			check.True( spawn.Chosen is null, "an unknown entry chooses nothing" );

			var gate = holder.AddComponent<CircuitGateTool>( false );
			check.Equal( "gate.add", gate.Chosen?.Id, "Gate starts on Add" );
			foreach ( var entry in CircuitCatalog.All() )
			{
				if ( CircuitVoice.Disabled( entry.Id ) )
				{
					check.True( !spawn.Offers( entry.Id ) && !gate.Offers( entry.Id ), $"{entry.Id} disabled in both tools" );
					continue;
				}
				check.True( spawn.Offers( entry.Id ) == !entry.IsGate && gate.Offers( entry.Id ) == entry.IsGate,
					$"{entry.Id} belongs to exactly one tool" );
			}
			gate.Choose( "chip" );
			check.Equal( "gate.add", gate.Entry, "Gate ignores components" );
			spawn.Choose( "display.lamp" );
			spawn.Choose( "gate.add" );
			check.Equal( "display.lamp", spawn.Entry, "Component ignores gates" );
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
