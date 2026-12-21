using Sandbox.UI;

public static class CircuitMotionPreviewTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var place = new CircuitPlacer( false );
		var sheet = new CircuitCatalogSheet( place );
		try
		{
			var sensor = rig.Spawn( "sensor.gps" );
			var add = rig.Spawn( "gate.add" );
			var button = rig.Spawn( "input.button" );
			check.Equal( null, rig.Wire( sensor, "X", add, "A" ), "wire one output" );
			var wire = add.WireInto( "A" );
			place.Choose( "sensor.gps" );
			place.Editing = true;
			sheet.Tick();
			sheet.ShowConnections( sensor );
			Groups( check, sheet, "existing" );
			sheet.ToggleAdvanced();
			sheet.ToggleAdvanced();
			check.True( sheet.Descendants.OfType<Panel>().Any( p => p.HasClass( "part-advanced" ) && !p.HasClass( "expanded" ) ), "Advanced collapsed" );
			check.True( sheet.Descendants.OfType<Label>().Any( l => l.HasClass( "port-link" ) && l.Text.StartsWith( "X →" ) ), "existing link stays visible" );
			sheet.ToggleAdvanced();
			check.True( wire is not null && add.WireInto( "A" ) == wire, "reopening keeps the original wire" );
			sheet.ShowConnections( button );
			Groups( check, sheet, "proposed" );
			place.Choose( "input.button" );
			sheet.ShowConnections( button );
			check.True( !sheet.Descendants.OfType<Label>().Any( l => l.HasClass( "motion-group" ) ), "switch removes groups" );
			check.True( wire is not null && add.WireInto( "A" ) == wire, "preview preserves actual connection" );
			return check.Result();
		}
		finally
		{
			sheet.Delete( true );
			rig.Dispose();
		}
	}

	static void Groups( CircuitCheck check, CircuitCatalogSheet sheet, string phase )
	{
		var labels = sheet.Descendants.OfType<Label>();
		check.Equal( 3, labels.Count( l => l.HasClass( "motion-group" ) ), phase + " group count" );
		var rows = labels.Where( l => l.HasClass( "motion-outputs" ) ).Select( l => l.Text );
		check.Equal( "Position · Vector, X · Number, Y · Number, Z · Number|Angle · Angle, Pitch · Number, Yaw · Number, Roll · Number|Speed · Number, Velocity · Vector",
			string.Join( "|", rows ), phase + " real port types in each section" );
	}
}
