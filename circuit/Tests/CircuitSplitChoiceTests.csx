/// <summary>Checks catalog membership and saved choice normalization without activating a tool.</summary>
public static class CircuitSplitChoiceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var component = new CircuitPlacer( false );
		var gate = new CircuitPlacer( true );
		var ids = CircuitCatalog.All().Select( entry => entry.Id ).ToList();
		var gateIds = ids.Where( id => id.StartsWith( "gate.", StringComparison.Ordinal ) ).ToList();
		var componentIds = ids.Except( gateIds ).ToList();
		check.Equal( 67, gateIds.Count, "the catalog has 67 gates" );
		check.Equal( 37, componentIds.Count, "the catalog has 37 non-gate placement records" );
		check.True( gateIds.Contains( "gate.player_filter" ), "Player Filter belongs to the Gate catalog" );
		check.True( gate.Choices.Select( entry => entry.Id ).SequenceEqual( gateIds ), "Gate shows each gate once, in catalog order" );
		check.True( component.Choices.Select( entry => entry.Id ).SequenceEqual( componentIds ), "Component shows each non-gate once, in catalog order" );

		component.Entry = "gate.counter";
		component.Settings = "{\"Step\":5}";
		CircuitSpawnTool.NormalizeRestoredChoice( component );
		check.Equal( "input.button", component.Chosen?.Id, "a restored legacy gate falls back to Button" );
		check.Equal( null, component.Settings, "the legacy gate settings are cleared" );

		const string lampSettings = "{\"Brightness\":2}";
		component.Entry = "display.lamp";
		component.Settings = lampSettings;
		CircuitSpawnTool.NormalizeRestoredChoice( component );
		check.Equal( "display.lamp", component.Chosen?.Id, "a valid restored component is preserved" );
		check.Equal( lampSettings, component.Settings, "settings for the valid choice are preserved exactly" );
		return check.Result();
	}
}
