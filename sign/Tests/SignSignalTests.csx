/// <summary>Sandbox's wiring sees the screen's inputs, and each does what it says.</summary>
public static class SignSignalTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var go = SignServerHost.Spawn( Connection.Local, SignFixture.Design( "{number}" ), new Transform( SignFixture.Origin() + Vector3.Left * 600f ), null );

		try
		{
			var screen = go.GetComponent<SignScreen>();
			var inputs = SignalSystem.GetInputs( screen ).Select( x => x.Id ).ToList();
			check.True( inputs.Contains( "Shown" ), "Shown input: " + string.Join( ",", inputs ) );
			check.True( inputs.Contains( "Number" ), "Number input" );
			check.True( inputs.Contains( "Toggle" ), "Toggle input" );

			check.True( screen.Shown, "shown to start" );
			screen.ToggleShown();
			check.True( !screen.Shown, "toggled off" );
			screen.ToggleShown();
			screen.Number = 42f;
			check.Equal( "42", SignText.Resolve( "{number}", new SignContext { Number = screen.Number } ), "number shows" );
		}
		finally
		{
			SignFixture.Destroy( go );
		}
		return check.Result();
	}
}
