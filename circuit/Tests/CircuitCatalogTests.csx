/// <summary>
/// The catalogue: ids are unique and stable, every entry makes its component, and the gate list
/// covers every category in the plan.
/// </summary>
public static class CircuitCatalogTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var all = CircuitCatalog.All().Where( any => !any.IsExtension ).ToList();

		check.Equal( all.Count( x => x.Id.StartsWith( "gate." ) ), CircuitCatalog.Gates().Count(), "every gate is in the gate list" );
		check.Equal( all.Count, all.Select( x => x.Id ).Distinct().Count(), "ids are unique" );
		check.True( CircuitCatalog.Find( "gate.add" )?.Title == "#circuit.gate.add", "find by id" );
		check.True( CircuitCatalog.Find( "nope" ) is null && CircuitCatalog.Find( null ) is null, "unknown ids find nothing" );
		check.True( CircuitCatalog.Gates().All( x => x.IsGate ), "the gate list is only gates" );

		foreach ( var category in new[] { "arithmetic", "comparison", "logic", "memory", "time", "selection", "trig", "vector", "string" } )
			check.True( all.Any( x => x.Category == "#circuit.category." + category ), $"category {category} has gates" );

		foreach ( var category in new[] { "input", "display", "sensor", "physics", "comms" } )
			check.True( all.Count( x => x.Category == "#circuit.category." + category ) >= 3, $"category {category} has components" );

		foreach ( var id in new[] { "input.button", "input.constant", "input.numpad", "input.numpad_output", "input.pod", "control.fading_door", "input.keypad", "display.camera", "display.monitor", "display.lamp", "display.indicator", "display.text_screen", "display.digital_screen", "display.console_screen", "display.sound_emitter", "sensor.gps", "sensor.gyroscope", "sensor.speedometer", "sensor.ranger", "sensor.target_finder", "physics.forcer", "physics.vector_thruster", "physics.hoverball", "physics.hydraulic", "physics.weight", "physics.latch", "comms.radio", "comms.plug", "comms.socket" } )
			check.True( CircuitCatalog.Find( id ) is not null, $"{id} is listed" );

		foreach ( var id in new[] { "gate.latch", "gate.counter", "gate.timer", "gate.pulse", "gate.delay", "gate.player_filter" } )
			check.True( CircuitCatalog.Find( id ) is not null, $"{id} is listed" );

		check.True( CircuitCatalog.Find( "gate.add" ).Matches( "ad" ), "search matches the name" );
		check.True( CircuitCatalog.Find( "gate.add" ).Matches( "arith" ), "search matches the category" );
		check.True( CircuitCatalog.Find( "gate.add" ).Matches( "" ), "empty search matches" );
		check.True( !CircuitCatalog.Find( "gate.add" ).Matches( "zzzz" ), "search can miss" );

		check.True( CircuitCatalog.Find( "control.fading_door" )?.Matches( "fading door" ) == true, "search for a fading door" );
		check.True( CircuitCatalog.Find( "input.keypad" )?.Matches( "PIN" ) == true, "search for a PIN keypad" );
		check.True( CircuitCatalog.Find( "display.camera" )?.Matches( "CCTV" ) == true, "search for the feed camera" );
		check.True( CircuitCatalog.Find( "display.monitor" )?.Matches( "CCTV" ) == true, "search for the feed monitor" );
		check.True( CircuitCatalog.Find( "input.camera" ) is null, "no player-view camera" );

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
				check.True( (entry.IsGate ? entry.Title.StartsWith( "#circuit.gate." ) : entry.Title.StartsWith( "#circuit." )) && entry.Icon.Length > 0, $"{entry.Id} has a phrase and an icon" );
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
