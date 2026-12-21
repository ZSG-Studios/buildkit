/// <summary>Default Button to Light through the live host wire and press request.</summary>
public static class CircuitFirstUseTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		var pawn = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || !pawn.IsValid() || pawn.Network.Owner != caller )
			return "requires a local caller pawn on the host";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var origin = pawn.WorldPosition + new Vector3( 48, 0, 0 );
		var clock = CircuitClock.State();
		var previous = clock.Override;
		var now = CircuitClock.Now();
		try
		{
			// This fixture checks functional delivery. The scale tests keep the real clock.
			clock.Override = () => now;
			var button = (CircuitButton)rig.Spawn( "input.button", origin );
			var light = (CircuitLamp)rig.Spawn( "display.lamp", origin + new Vector3( 48, 0, 0 ) );
			Ownable.Set( button.GameObject, caller );
			Ownable.Set( light.GameObject, caller );
			check.Equal( null, rig.Wire( button, "Out", light, "On" ), "default Out connects to On" );
			var wire = light.WireInto( "On" );
			check.True( wire is not null && wire.IsLive, "the one connection is live" );
			AssertState( check, button, light, 0.0, false, "initial" );

			button.PushOnHost( true );
			rig.Run( 1, 0 );
			AssertState( check, button, light, 1.0, true, "default press" );
			button.PushOnHost( false );
			rig.Run( 1, 0 );
			AssertState( check, button, light, 0.0, false, "default release" );
			var reach = CircuitPolicy.Current().Components.MaxPressDistance;
			check.True( reach > 0f, "the acceptance host has a finite press range" );
			if ( reach > 0f )
			{
				button.GameObject.WorldPosition = pawn.WorldPosition + Vector3.Forward * (reach + 64f);
				button.PushOnHost( true );
				rig.Run( 1, 0 );
				AssertState( check, button, light, 0.0, false, "out-of-range press" );
				button.GameObject.WorldPosition = origin;
			}

			button.OnValue = 7f;
			light.CastLight = false;
			check.True( light.WireInto( "On" ) == wire, "changing settings preserves the original connection" );
			button.PushOnHost( true );
			rig.Run( 1, 0 );
			AssertState( check, button, light, 7.0, true, "edited press still lights the lens" );

			// A mode-like Button setting clears the held state, while keeping the wire.
			button.Toggle = true;
			rig.Run( 1, 0 );
			AssertState( check, button, light, 0.0, false, "switching to Toggle while held" );
			check.True( light.WireInto( "On" ) == wire, "Toggle preserves the wire" );
			button.PushOnHost( true );
			button.PushOnHost( false );
			rig.Run( 1, 0 );
			AssertState( check, button, light, 7.0, true, "Toggle holds across release" );

			check.Equal( null, CircuitWiring.Unlink( caller, light, "On" ), "disconnect succeeds while the source is high" );
			rig.Run( 1, 0 );
			check.True( light.WireInto( "On" ) is null && light.Input( "On" )?.IsOn == false && !light.ShowingLit,
				"loss of the connection resets the input and turns off the lens" );
			check.Equal( 7.0, CircuitTestRig.Number( button ), "disconnect leaves the source high" );
		}
		finally
		{
			clock.Override = previous;
			rig.Dispose();
		}
		return check.Result();
	}

	static void AssertState( CircuitCheck check, CircuitButton button, CircuitLamp light, double output, bool lit, string stage )
	{
		check.Equal( output, CircuitTestRig.Number( button ), stage + " publishes the button value" );
		check.Equal( lit, light.Input( "On" )?.IsOn ?? !lit, stage + " delivers the wire signal" );
		check.Equal( lit, light.ShowingLit, stage + " updates the lens state" );
	}
}
