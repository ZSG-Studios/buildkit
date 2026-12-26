public static class CircuitModernMenuTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var choices = CircuitCatalog.All().Where( any => !any.IsExtension ).ToList().Where( item => !item.IsGate && CircuitMenu.Visible( item.Id ) ).ToList();
		// Every part is found in the menu: in a row of its own, in its family's row, or through its own tool.
		foreach ( var entry in CircuitCatalog.All().Where( item => !item.IsGate && !item.IsExtension && item.Id != "control.fading_door" && item.Id != "chip" ) )
			check.True( choices.Any( item => item.Id == CircuitMenu.Family( entry.Id ) ), entry.Id + " is reached from a menu row" );
		foreach ( var gate in CircuitCatalog.Gates() )
			check.True( CircuitMenu.Visible( gate.Id ), gate.Id + " has a row of its own" );
		check.Equal( 7, CircuitCatalog.All().Where( any => !any.IsExtension ).ToList().Count( item => CircuitTvSize.Screen( item.Id ) ), "seven screens" );
		check.True( choices.Any( item => item.Id == "sensor.gps" && item.Matches( "gps" ) && item.Matches( "speedometer" ) ), "motion aliases" );
		check.True( !choices.Any( item => item.Id == "control.fading_door" || item.Id == "chip" ), "dedicated tools" );
		var rig = new CircuitTestRig();
		try
		{
			foreach ( var id in new[] { "display.graph", "display.gauge", "display.progress" } )
			{
				var screen = (CircuitMeterScreen)rig.Spawn( id );
				screen.Units = "km/h";
				rig.Feed( screen, "Value", 125.0 );
				for ( var i = 0; i < 40; i++ ) screen.RunThink( 0.1f );
				check.True( screen.Showing.Contains( "125 km/h" ), id + " unclipped reading" );
				if ( id == "display.graph" ) check.Equal( 24, screen.Showing.Split( '\n' ).Last().Length, "bounded graph" );
				screen.Minimum = 100;
				screen.Maximum = 100;
				screen.RunEvaluate();
				check.True( screen.Showing.StartsWith( "MIN" ), id + " invalid range" );
			}
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
