/// <summary>
/// The catalogue: ids are unique and stable, every entry makes its component, and the gate list
/// covers every category in the plan.
/// </summary>
public static class CircuitCatalogTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var all = CircuitCatalog.All();

		check.True( all.Count >= 60, $"the first gate set is listed ({all.Count})" );
		check.Equal( all.Count, all.Select( x => x.Id ).Distinct().Count(), "ids are unique" );
		check.True( CircuitCatalog.Find( "gate.add" )?.Title == "#circuit.gate.add", "find by id" );
		check.True( CircuitCatalog.Find( "nope" ) is null && CircuitCatalog.Find( null ) is null, "unknown ids find nothing" );
		check.True( CircuitCatalog.Gates().All( x => x.IsGate ), "the gate list is only gates" );

		foreach ( var category in new[] { "arithmetic", "comparison", "logic", "memory", "time", "selection", "trig", "vector", "string" } )
			check.True( all.Any( x => x.Category == "#circuit.category." + category ), $"category {category} has gates" );

		foreach ( var id in new[] { "gate.latch", "gate.counter", "gate.timer", "gate.pulse", "gate.delay" } )
			check.True( CircuitCatalog.Find( id ) is not null, $"{id} is listed" );

		check.True( CircuitCatalog.Find( "gate.add" ).Matches( "ad" ), "search matches the name" );
		check.True( CircuitCatalog.Find( "gate.add" ).Matches( "arith" ), "search matches the category" );
		check.True( CircuitCatalog.Find( "gate.add" ).Matches( "" ), "empty search matches" );
		check.True( !CircuitCatalog.Find( "gate.add" ).Matches( "zzzz" ), "search can miss" );

		var go = new GameObject( true, "circuit_catalog_test" );
		try
		{
			foreach ( var entry in all )
			{
				var component = entry.Create( go );
				check.True( component.IsValid(), $"{entry.Id} makes a component" );
				if ( !component.IsValid() ) continue;

				check.True( component.Ports.Outputs.Count + component.Ports.Inputs.Count > 0, $"{entry.Id} has a port" );
				check.True( entry.IsGate == entry.Id.StartsWith( "gate." ), $"{entry.Id} is a gate only when its id says so" );
				check.True( entry.Title.StartsWith( entry.IsGate ? "#circuit.gate." : "#circuit.component." ) && entry.Icon.Length > 0, $"{entry.Id} has a phrase and an icon" );
				component.Destroy();
			}
		}
		finally
		{
			go.Destroy();
			CircuitSystem.Prune();
		}

		return check.Result();
	}
}
