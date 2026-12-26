/// <summary>Checks catalog membership and saved choice normalization without activating a tool.</summary>
public static class CircuitSplitChoiceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var component = new CircuitPlacer( false );
		var gate = new CircuitPlacer( true );
		var ids = CircuitCatalog.All().Where( any => !any.IsExtension ).ToList().Select( entry => entry.Id ).ToList();
		var gateIds = ids.Where( id => id.StartsWith( "gate.", StringComparison.Ordinal ) ).ToList();
		var componentIds = ids.Except( gateIds ).ToList();
		check.True( gateIds.SequenceEqual( CircuitCatalog.Gates().Select( entry => entry.Id ) ), "the gate list holds every catalog gate" );
		check.True( componentIds.Count > 0, "the catalog has non-gate placement records" );
		check.True( gateIds.Contains( "gate.player_filter" ), "Player Filter belongs to the Gate catalog" );
		check.True( gate.Choices.Select( entry => entry.Id ).SequenceEqual( gateIds ), "Gate shows each gate once, in catalog order" );
		// An installed add-on (the test project links the Kestrel turret) adds rows after the built-ins.
		check.True( component.Choices.Where( entry => !entry.IsExtension ).Select( entry => entry.Id ).SequenceEqual( componentIds ), "Component shows each non-gate once, in catalog order (rows: "
			+ string.Join( ",", component.Choices.Where( entry => !entry.IsExtension ).Select( entry => entry.Id ) ) + ")" );
		check.Equal( component.Choices.Count(), component.Choices.Select( entry => entry.Id ).Distinct().Count(), "no Component row is repeated" );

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
