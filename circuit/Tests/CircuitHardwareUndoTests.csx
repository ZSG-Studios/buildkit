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
			var model = Model.Load( "models/sbox/doors/door_a/door_a.vmdl" );
			if ( model is null || model.IsError ) return "stock Door A model unavailable";
			prop.Model = model;
			var box = root.AddComponent<BoxCollider>();
			box.Scale = model.Bounds.Size;
			box.Center = model.Bounds.Center;
			Ownable.Set( root, Connection.Local );
			root.Enabled = true;
			var originalTransform = root.WorldTransform;
			var request = new CircuitDoorRequest { Caller = Connection.Local, Target = root, Hardware = "key", District = 1 };
			var install = CircuitDoorInstall.Hooks().Apply;
			var first = install( request );
			if ( !first.Ok || !first.Object.IsValid() ) return "install lock " + first.Reason;
			var one = rig.Keep( first.Object );
			var device = root.GetComponent<CircuitDoorDevice>();
			check.True( device.IsValid() && device.Hardware == "key" && device.District == 1 &&
				first.Object != root, "selected lock style uses its own undo marker" );
			request.Hardware = "smart";
			request.District = 3;
			var next = install( request );
			if ( next.Object.IsValid() && next.Object != root ) rig.Keep( next.Object );
			check.True( !next.Ok && !next.Object.IsValid() && device.IsValid() && device.Hardware == "key" && device.District == 1 &&
				root.GetComponent<CircuitDoorDevice>() == device, "fitted door cannot be replaced and gets no extra undo marker" );
			Undo( one );
			check.True( !root.GetComponent<CircuitDoorDevice>( true ).IsValid() && root.GetComponent<Prop>() == prop &&
				CircuitDoorTarget.OwnedBy( root, Connection.Local.Id ), "undo removes only the attachment" );
			check.True( CircuitDoorApi.CanInstall( root ) && prop.Model == model && box.IsValid() && box.Enabled,
				"undo restores the eligible bare stock leaf and collision" );
			check.Near( originalTransform.Position, root.WorldPosition, 0.01f, "undo preserves the original position" );
			check.Near( originalTransform.Rotation.Forward, root.WorldRotation.Forward, 0.001f, "undo preserves the original facing" );
			var afterUndo = install( request );
			var fresh = root.GetComponent<CircuitDoorDevice>();
			check.True( afterUndo.Ok && afterUndo.Object.IsValid() && afterUndo.Object != one &&
				fresh.IsValid() && fresh.Hardware == "smart" && fresh.District == 3,
				"a fresh install after undo gets the new selected style and marker" );
			if ( afterUndo.Object.IsValid() && afterUndo.Object != root ) Undo( rig.Keep( afterUndo.Object ) );
			check.True( CircuitDoorApi.CanInstall( root ) && root.GetComponent<Prop>() == prop, "second undo restores the same bare leaf" );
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
