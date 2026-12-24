/// <summary>The chip example: the buttons drive the chip's inputs, its outputs drive the screen and lamp.</summary>
public static class CircuitExampleChipTests
{
	public static string Run()
	{
		var rig = new CircuitExampleRig();
		var check = rig.Check;
		try
		{
			if ( !rig.Place( CircuitExamples.ChipCounter ) ) return rig.Finish();
			var press = rig.Part( "Count" ) as CircuitButton;
			var reset = rig.Part( "Reset" ) as CircuitButton;
			var chip = rig.Part( "Counter chip" ) as CircuitChipComponent;
			var screen = rig.Part( "Presses" ) as CircuitTextScreen;
			var lamp = rig.Part( "Odd" ) as CircuitLamp;
			check.True( press.IsValid() && reset.IsValid() && chip.IsValid() && screen.IsValid() && lamp.IsValid(), "all five parts" );
			if ( !press.IsValid() || !reset.IsValid() || !chip.IsValid() || !screen.IsValid() || !lamp.IsValid() ) return rig.Finish();
			CircuitExampleRig.Run();
			check.Equal( "", chip.Error ?? "", "the program runs" );
			for ( var i = 0; i < 3; i++ )
			{
				rig.Press( press );
				rig.Release( press );
			}
			check.Near( 3f, (float)screen.Input( "Value" ).Number, 0.1f, "the screen counts three presses" );
			check.True( lamp.ShowingLit, "the lamp shows an odd count" );
			rig.Press( reset );
			rig.Release( reset );
			check.Near( 0f, (float)screen.Input( "Value" ).Number, 0.1f, "reset clears the count" );
		}
		catch ( Exception e ) { check.True( false, e.Message ); }
		return rig.Finish();
	}
}
