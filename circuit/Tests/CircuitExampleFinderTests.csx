/// <summary>The finder example: the finder sees the player and the chip and lamp hear it.</summary>
public static class CircuitExampleFinderTests
{
	public static string Run()
	{
		var rig = new CircuitExampleRig();
		var check = rig.Check;
		try
		{
			if ( !rig.Place( CircuitExamples.FinderAim ) ) return rig.Finish();
			var finder = rig.Part( "Target finder" ) as CircuitTargetFinder;
			var chip = rig.Part( "Turret pointer" ) as CircuitChipComponent;
			var lamp = rig.Part( "Target found" ) as CircuitLamp;
			check.True( finder.IsValid() && chip.IsValid() && lamp.IsValid(), "finder, chip and lamp" );
			if ( !finder.IsValid() || !chip.IsValid() || !lamp.IsValid() ) return rig.Finish();
			CircuitExampleRig.Run();
			finder.Search();
			CircuitExampleRig.Run();
			check.True( finder.Output( "Found" ).IsOn, "the finder sees the player" );
			check.Equal( "", chip.Error ?? "", "the pointer program runs" );
			check.True( chip.Output( "Aiming" ).IsOn, "the chip aims at the target" );
			check.True( lamp.ShowingLit, "the lamp lights" );
		}
		catch ( Exception e ) { check.True( false, e.Message ); }
		return rig.Finish();
	}
}
