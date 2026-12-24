/// <summary>
/// Items 5 and 8 through the game's Use action on the local player's controller: the keypad and door
/// prompts and presses, and a button that sends a Remote Notifier notice. Parts are moved onto the
/// player's eye ray, so no aim has to wait for a frame.
/// </summary>
public static class CircuitUseRealPathTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !player.Controller.IsValid() ) return "needs the local player";
		var controller = player.Controller;
		var rig = new CircuitTestRig();
		try
		{
			CircuitLimits.Reset();
			CircuitNotifier.ResetRates();
			controller.StopPressing();
			Input.SetAction( controller.UseButton, false );
			Keypad( check, rig, player );
			Door( check, rig, player );
			Notifier( check, rig, player );
		}
		finally
		{
			Input.SetAction( controller.UseButton, false );
			controller.StopPressing();
			CircuitNotifier.ResetRates();
			CircuitLimits.Reset();
			rig.Dispose();
		}
		return check.Result();
	}

	static void Use( Player player )
	{
		var controller = player.Controller;
		Input.SetAction( controller.UseButton, true );
		controller.UpdateLookAt();
		Input.SetAction( controller.UseButton, false );
		controller.UpdateLookAt();
		controller.StopPressing();
	}

	static void Keypad( CircuitCheck check, CircuitTestRig rig, Player player )
	{
		var ray = player.EyeTransform.ForwardRay;
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "input.keypad",
			Surface = new Transform( ray.Project( 40 ), Rotation.LookAt( -ray.Forward ) )
		} );
		check.True( result.Ok, $"a keypad places: {result.Reason}" );
		if ( !result.Ok ) return;
		var root = rig.Keep( result.Object );
		Ownable.Set( root, Connection.Local );
		root.Enabled = true;
		var pad = root.GetComponent<CircuitKeypad>();

		void Aim( int key )
		{
			var face = CircuitKeypadLayout.Surface( root );
			var at = face.PointToWorld( CircuitKeypadLayout.Centre( key, CircuitField.Uses( root, "keypad" ) ) );
			root.WorldPosition += ray.Project( 40 ) - at;
			player.Controller.UpdateLookAt();
		}

		void Tap( int key )
		{
			Aim( key );
			Use( player );
		}

		Aim( 5 );
		check.True( player.Controller.Hovered == pad, "the player looks at the keypad" );
		check.True( player.InteractionHint is not null, "the keypad shows a prompt" );
		Tap( 5 );
		check.Equal( 1, pad.Mask.Length, "Use presses the aimed key" );
		player.Controller.UpdateLookAt();
		check.Equal( "5", player.InteractionHint?.Title, "the prompt names the aimed key" );
		Tap( 10 );
		check.Equal( 0, pad.Mask.Length, "the delete key removes the digit" );

		foreach ( var digit in new[] { 4, 3, 2, 1 } ) Tap( digit );
		Tap( 12 );
		foreach ( var digit in new[] { 4, 3, 2, 1 } ) Tap( digit );
		Tap( 11 );
		check.True( CircuitTestRig.Bool( pad, "Grant" ), $"a PIN set and entered with Use grants ({pad.DisplayText})" );
		root.Enabled = false;
	}

	static void Door( CircuitCheck check, CircuitTestRig rig, Player player )
	{
		var ray = player.EyeTransform.ForwardRay;
		var root = rig.Object( "circuit_test_use_door", ray.Project( 60 ) );
		root.WorldRotation = Rotation.LookAt( -ray.Forward.WithZ( 0 ).Normal );
		root.AddComponent<BoxCollider>().Scale = new Vector3( 4, 56, 96 );
		var device = root.AddComponent<CircuitDoorDevice>();
		device.Configure( "keypad" );

		var key = device.KeypadFace( false ).PointToWorld( CircuitKeypadLayout.Centre( 7, true ) );
		root.WorldPosition += ray.Project( 50 ) - key;
		check.Equal( 7, device.Aim( player ), "the aim finds key 7 on the door keypad" );
		player.Controller.UpdateLookAt();
		check.Equal( "7", player.InteractionHint?.Title, "the door keypad prompt names the key" );

		// The handle is checked on a key lock: a keypad door's lever middle lies behind its keys, which win the aim.
		device.Configure( "key" );
		var pose = CircuitDoorMount.Pose( root, "key" );
		var model = CircuitDoorMount.PartModel( "key", 0, device.District );
		var handle = CircuitDoorMount.PartPose( pose, "key", model, 0, device.District ).PointToWorld( model.Bounds.Center );
		root.WorldPosition += ray.Project( 50 ) - handle;
		player.Controller.UpdateLookAt();
		check.Equal( "#circuit.use.handle", player.InteractionHint?.Title, "the door handle prompt" );
		root.Enabled = false;
	}

	static void Notifier( CircuitCheck check, CircuitTestRig rig, Player player )
	{
		var ray = player.EyeTransform.ForwardRay;
		CircuitComponent Place( string id, Vector3 at )
		{
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = Connection.Local, Entry = id, Surface = new Transform( at, Rotation.LookAt( -ray.Forward ) )
			} );
			check.True( result.Ok, $"{id} places: {result.Reason}" );
			if ( !result.Ok ) return null;
			var go = rig.Keep( result.Object );
			Ownable.Set( go, Connection.Local );
			go.Enabled = true;
			return go.GetComponent<CircuitComponent>();
		}

		var button = Place( "input.button", ray.Project( 48 ) ) as CircuitButton;
		var notifier = Place( "comms.notifier", ray.Project( 48 ) + player.EyeTransform.Rotation.Right * 30 ) as CircuitNotifier;
		if ( button is null || notifier is null ) return;
		check.True( rig.Wire( button, "Out", notifier, "Send" ) is null, "a button wires into Send" );
		rig.Run( 2, 0.02f );
		check.Equal( 0, notifier.Sent, "nothing is sent before Use" );

		player.Controller.UpdateLookAt();
		check.True( player.Controller.Hovered == button, "the player looks at the button" );
		Input.SetAction( player.Controller.UseButton, true );
		player.Controller.UpdateLookAt();
		rig.Run( 2, 0.02f );
		check.Equal( 1, notifier.Sent, "pressing Use sends one notice" );
		check.Equal( "Signal received", notifier.LastShown, "the owner sees the text" );
	}
}
