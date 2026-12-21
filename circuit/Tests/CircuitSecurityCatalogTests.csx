/// <summary>Each new device resolves to its own component without activating a tool or device.</summary>
public static class CircuitSecurityCatalogTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var componentTool = new CircuitPlacer( false );
		var gateTool = new CircuitPlacer( true );
		try
		{
			CheckFadingProperty( check, rig, componentTool, gateTool );
			check.True( Create( check, rig, componentTool, gateTool, "input.keypad" ) is CircuitKeypad, "Keypad creates CircuitKeypad" );
			check.True( Create( check, rig, componentTool, gateTool, "display.camera" ) is CircuitFeedCamera, "CCTV Camera creates CircuitFeedCamera" );
			check.True( Create( check, rig, componentTool, gateTool, "display.monitor" ) is CircuitMonitor, "Monitor creates CircuitMonitor" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckFadingProperty( CircuitCheck check, CircuitTestRig rig, CircuitPlacer componentTool, CircuitPlacer gateTool )
	{
		const string door = "control.fading_door";
		check.True( CircuitCatalog.Find( door ) is not null, "the fading property keeps its catalogue ID" );
		check.True( componentTool.Offers( door ) && !gateTool.Offers( door ), "the fading property is offered only by Component" );
		check.True( CircuitLooks.Find( door ) is null, "the fading property has no standalone body look" );

		var before = Game.ActiveScene.GetAllObjects( false ).Select( go => go.Id ).ToHashSet();
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = door, Surface = new Transform( Vector3.Zero, Rotation.Identity )
		} );
		check.True( !result.Ok && !result.Object.IsValid(), "the host refuses to spawn a fading door without a target prop" );
		if ( result.Object.IsValid() && !before.Contains( result.Object.Id ) ) rig.Keep( result.Object );
	}

	static CircuitComponent Create( CircuitCheck check, CircuitTestRig rig, CircuitPlacer componentTool, CircuitPlacer gateTool, string id )
	{
		var entry = CircuitCatalog.Find( id );
		check.True( entry is not null, id + " is registered" );
		if ( entry is null ) return null;

		check.True( componentTool.Offers( id ), id + " is offered by Component" );
		check.True( !gateTool.Offers( id ), id + " is excluded from Gate" );

		var owner = rig.Keep( new GameObject( false, "circuit_catalog_smoke_" + id ) );
		var part = entry.Create( owner );
		check.True( part.IsValid() && part.GameObject == owner && !owner.Enabled, id + " factory uses only the disabled fixture root" );
		return part;
	}
}