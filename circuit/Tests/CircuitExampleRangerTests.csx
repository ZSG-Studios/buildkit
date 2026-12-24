/// <summary>The ranger example: something in front of the ranger lights the lamp and shows its distance.</summary>
public static class CircuitExampleRangerTests
{
	public static string Run()
	{
		var rig = new CircuitExampleRig();
		var check = rig.Check;
		var player = Player.FindLocalPlayer();
		var home = player.WorldPosition;
		GameObject blocker = null;
		try
		{
			if ( !rig.Place( CircuitExamples.RangerLamp ) ) return rig.Finish();
			var ranger = rig.Part( "Ranger" ) as CircuitRanger;
			var lamp = rig.Part( "Someone here" ) as CircuitLamp;
			var screen = rig.Part( "Distance" ) as CircuitTextScreen;
			check.True( ranger.IsValid() && lamp.IsValid() && screen.IsValid(), "ranger, lamp and screen" );
			if ( !ranger.IsValid() || !lamp.IsValid() || !screen.IsValid() ) return rig.Finish();

			player.WorldPosition = home + Vector3.Up * 2000f;
			ranger.Measure();
			CircuitExampleRig.Run();
			check.True( !lamp.ShowingLit, "the lamp is off with nothing in front" );

			blocker = new GameObject( true, "circuit_test_blocker" );
			blocker.WorldPosition = ranger.WorldPosition + ranger.WorldRotation.Forward * 50f;
			blocker.AddComponent<BoxCollider>().Scale = new Vector3( 10 );
			ranger.Measure();
			CircuitExampleRig.Run();
			check.True( lamp.ShowingLit, "something in front lights the lamp" );
			check.Near( (float)ranger.Output( "Distance" ).Number, (float)screen.Input( "Value" ).Number, 0.1f, "the screen shows the distance" );
			check.True( ranger.Output( "Distance" ).Number > 20, "the distance is measured" );
		}
		finally
		{
			player.WorldPosition = home;
			blocker?.Destroy();
		}
		return rig.Finish();
	}
}
