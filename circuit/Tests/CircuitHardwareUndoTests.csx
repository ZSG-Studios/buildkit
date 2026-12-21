/// <summary>Undo changes the mount in place and never removes the player's prop.</summary>
public static class CircuitHardwareUndoTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !Networking.IsHost ) return "requires a solo host player";
		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Keep( new GameObject( false, "circuit_hardware_restore" ) );
			root.WorldPosition = player.EyeTransform.Position + Vector3.Up * 480f;
			root.Tags.Add( "removable" );
			var prop = root.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			Ownable.Set( root, Connection.Local );
			root.Enabled = true;
			var request = new CircuitDoorRequest { Caller = Connection.Local, Target = root, Hardware = "handle", Side = -1 };
			var install = CircuitDoorInstall.Hooks().Apply;
			var first = install( request );
			if ( !first.Ok ) return "install handle " + first.Reason;
			var one = rig.Keep( first.Object );
			var device = root.GetComponent<CircuitDoorDevice>();
			request.Hardware = "smart";
			request.Side = 1;
			request.Height = 3.5f;
			var next = install( request );
			if ( !next.Ok ) return "replace handle " + next.Reason;
			var two = rig.Keep( next.Object );
			check.True( device.IsValid() && device.Hardware == "smart" && device.Side == 1 && device.Height == 3.5f, "replacement keeps the device" );
			Undo( two );
			check.True( device.IsValid() && device.Hardware == "handle" && device.Side == -1 && device.Height == 0, "undo restores previous hardware and placement" );
			Undo( one );
			check.True( !root.GetComponent<CircuitDoorDevice>( true ).IsValid() && root.GetComponent<Prop>() == prop &&
				CircuitDoorTarget.OwnedBy( root, Connection.Local.Id ), "undo removes only the attachment" );
			return check.Result();
		}
		finally { rig.Dispose(); }
	}

	static void Undo( GameObject marker )
	{
		var runner = CircuitTickRunner.Ensure( marker.Scene );
		marker.Destroy();
		runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { marker } } );
	}
}
