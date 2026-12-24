public static class CircuitModernMenuTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var choices = CircuitCatalog.All().Where( any => !any.IsExtension ).ToList().Where( item => !item.IsGate && CircuitMenu.Visible( item.Id ) ).ToList();
		check.Equal( CircuitVoice.Available() ? 25 : 24, choices.Count, "visible component families" );
		const string sound = "display.sound_emitter";
		const string voice = "output.voice_speaker";
		check.Equal( sound, CircuitMenu.Family( voice ), "Speaker defaults to Sound" );
		check.Equal( "#circuit.mode.sound_mode", CircuitMenu.Mode( sound ), "Sound mode" );
		check.Equal( "#circuit.mode.voice", CircuitMenu.Mode( voice ), "Voice mode" );
		check.Equal( "circuit/field/sound_emitter.vmdl", CircuitField.PathFor( voice ), "shared Speaker model" );
		for ( int district = 0; district < 4; district++ )
			check.Equal( CircuitField.PathFor( sound, district ), CircuitField.PathFor( voice, district ), "same Speaker finish " + district );
		var installed = CircuitVoice.Available();
		Game.Scripting.Globals.Set<bool>( CircuitVoice.Installed, true );
		var restore = CircuitGameItems.Restrict( new[] { sound } );
		try
		{
			check.True( !CircuitMenu.Visible( sound ) && CircuitMenu.Visible( voice )
				&& CircuitCatalog.Find( voice ).Matches( "speaker" ), "Voice remains reachable without Sound" );
		}
		finally { restore(); }
		restore = CircuitGameItems.Restrict( new[] { voice } );
		try
		{
			check.True( CircuitMenu.Visible( sound ) && !CircuitMenu.Visible( voice )
				&& !CircuitCatalog.Find( sound ).Matches( "voice speaker" ), "Sound hides unavailable Voice search terms" );
		}
		finally { restore(); Game.Scripting.Globals.Set<bool>( CircuitVoice.Installed, installed ); }
		check.Equal( 67, CircuitCatalog.Gates().Count(), "67 gates separate" );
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
