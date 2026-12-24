/// <summary>
/// A stock button wired to a screen the way Sandbox stores a wire: what the button emits shows,
/// hides and numbers the screen.
/// </summary>
public static class SignWiringTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var go = SignServerHost.Spawn( Connection.Local, SignFixture.Design( "{number}" ), new Transform( SignFixture.Origin() + Vector3.Left * 600f ), null );
		var holder = new GameObject( true, "sign_test_button" );
		holder.WorldPosition = go.WorldPosition + Vector3.Up * 100f;

		try
		{
			var screen = go.GetComponent<SignScreen>();
			var button = holder.AddComponent<ButtonEntity>();

			Wire( button, screen, "Shown" );
			button.Pressed.Emit( button, true );
			check.True( screen.Shown, "a signal that is on shows the screen" );
			button.Pressed.Emit( button, false );
			check.True( !screen.Shown, "and off hides it" );

			Wire( button, screen, "Toggle" );
			button.Pressed.Emit( button, true );
			check.True( screen.Shown, "a press toggles it back" );
			button.Pressed.Emit( button, false );
			check.True( screen.Shown, "a release doesn't toggle again" );

			Wire( button, screen, "Number" );
			button.Pressed.Emit( button, 5f );
			check.Equal( 5f, screen.Number, "the number arrives" );
		}
		finally
		{
			SignFixture.Destroy( holder );
			SignFixture.Destroy( go );
		}
		return check.Result();
	}

	static void Wire( ButtonEntity button, SignScreen screen, string input )
	{
		button.Pressed.Connections.Clear();
		button.Pressed.Connections.Add( new SignalConnection { Target = screen, Input = input } );
	}
}
