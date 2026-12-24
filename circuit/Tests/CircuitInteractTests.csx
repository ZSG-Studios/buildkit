/// <summary>
/// Looking at a placed button shows the Use prompt, and the game's Use action presses it. Drives the
/// local player's own controller, the way Sandbox runs it each frame.
/// </summary>
public static class CircuitInteractTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !player.Controller.IsValid() ) return "needs the local player";
		var controller = player.Controller;
		var use = controller.UseButton;
		var rig = new CircuitTestRig();
		try
		{
			controller.StopPressing();
			Input.SetAction( use, false );
			// Where the player already looks: the eye follows a turned view only on the next frame.
			var forward = controller.EyeTransform.Forward;
			var spot = controller.EyePosition + forward * 48f;

			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = Connection.Local, Entry = "input.button", Surface = new Transform( spot, Rotation.LookAt( -forward ) )
			} );
			if ( !result.Ok ) return "button spawn failed: " + result.Reason;
			var root = rig.Keep( result.Object );
			Ownable.Set( root, Connection.Local );
			root.Enabled = true;
			var button = root.GetComponent<CircuitButton>();

			controller.UpdateLookAt();
			check.True( controller.Hovered == button, "the player looks at the button" );
			check.Equal( "#circuit.use.press", player.InteractionHint?.Title, "the prompt is shown" );

			Input.SetAction( use, true );
			controller.UpdateLookAt();
			check.True( button.IsOn, "Use presses it" );
			Input.SetAction( use, false );
			controller.UpdateLookAt();
			check.True( !button.IsOn, "and letting go releases it" );

			button.Toggle = true;
			controller.UpdateLookAt();
			check.Equal( "#circuit.use.turn_on", player.InteractionHint?.Title, "toggle prompt when off" );
			button.Push( true );
			controller.UpdateLookAt();
			check.Equal( "#circuit.use.turn_off", player.InteractionHint?.Title, "toggle prompt when on" );

			root.WorldPosition = spot + Vector3.Up * 500f;
			controller.UpdateLookAt();
			check.True( player.InteractionHint is null, "no prompt when looking away" );

			// The host's own check, which a modified client cannot skip.
			root.WorldPosition = spot;
			CircuitLimits.Reset();
			check.True( CircuitLimits.CheckPress( button, Connection.Local, Time.NowDouble ), "a button in sight may be pressed" );
			var wall = rig.Object( "circuit_test_wall", controller.EyePosition + forward * 24f );
			wall.WorldRotation = Rotation.LookAt( forward );
			wall.AddComponent<BoxCollider>().Scale = new Vector3( 4, 160, 160 );
			CircuitLimits.Reset();
			check.True( !CircuitLimits.CheckPress( button, Connection.Local, Time.NowDouble ), "not through a wall" );
			wall.Destroy();
			CircuitLimits.Reset();

			check.Equal( "7", CircuitInteract.Keypad( 7, false ).Title, "digit key" );
			check.Equal( "#circuit.use.enter", CircuitInteract.Keypad( 11, false ).Title, "enter key" );
			check.True( !CircuitInteract.Keypad( 12, false ).Enabled, "set PIN greyed for others" );
			check.True( CircuitInteract.Keypad( 12, true ).Enabled, "set PIN for the owner" );
			check.True( !CircuitInteract.Keypad( -1, true ).Enabled, "between keys" );
			check.True( CircuitInteract.Door( -2, true ) is null, "no prompt off the fitting" );
			check.Equal( "#circuit.use.handle", CircuitInteract.Door( -1, true )?.Title, "door handle" );
			check.Equal( "#circuit.use.reader", CircuitInteract.Door( -3, true )?.Title, "door reader" );
		}
		finally
		{
			Input.SetAction( use, false );
			controller.StopPressing();
			rig.Dispose();
		}
		return check.Result();
	}
}
