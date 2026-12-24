/// <summary>Settings updates require the original owned attachment and keep existing wires.</summary>
public static class CircuitDoorEditTests
{
	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		var edit = CircuitDoorInstall.Hooks().EditFade;
		if ( !player.IsValid() || CircuitDoorInstall.Hooks().Host is null ) return "Door edit needs a local host and hook";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var rate = policy.SpawnsPerSecond;
		try
		{
			policy.SpawnsPerSecond = 0;
			var root = rig.Keep( new GameObject( false, "door_edit_test" ) );
			root.WorldPosition = player.EyeTransform.Position + Vector3.Up * 300;
			var prop = root.AddComponent<Prop>();
			prop.Model = Model.Cube;
			prop.IsStatic = true;
			Ownable.Set( root, Connection.Local );
			var door = root.AddComponent<CircuitFadingDoor>();
			door.CatalogId = "control.fading_door";
			root.Enabled = true;
			var input = rig.Spawn( "input.constant" );
			var output = rig.Spawn( "gate.negate" );
			Ownable.Set( input.GameObject, Connection.Local );
			Ownable.Set( output.GameObject, Connection.Local );
			check.Equal( null, rig.Wire( input, "Out", door, "Open" ), "incoming connection" );
			check.Equal( null, rig.Wire( door, "IsOpen", output, "A" ), "outgoing connection" );
			var before = door.WireInto( "Open" );
			var after = output.WireInto( "A" );
			var request = new CircuitFadeEdit
			{
				Caller = Connection.Local, Door = door, Previous = door.Activation, PreviousSeconds = door.Seconds,
				Settings = "{\"Activation\":1,\"Seconds\":6}"
			};
			check.Equal( null, edit( request ), "owned edit" );
			check.True( door.Activation == CircuitDoorActivation.Hold && door.Seconds == 6, "both values changed" );
			check.Equal( "circuit.refuse.stale_preview", edit( request ), "stale request" );
			request.Previous = door.Activation;
			request.PreviousSeconds = door.Seconds;
			request.Settings = "{\"Activation\":2,\"Seconds\":999}";
			check.True( edit( request ) is not null && door.Activation == CircuitDoorActivation.Hold, "invalid duration rejects both fields" );
			request.Settings = "{\"Seconds\":9}";
			check.Equal( null, edit( request ), "duration only" );
			check.True( door.Seconds == 9 && door.Activation == CircuitDoorActivation.Hold, "unspecified mode unchanged" );
			request.PreviousSeconds = 9;
			request.Settings = "{\"Seconds\":4}";
			request.Caller = null;
			check.True( edit( request ) is not null && door.Seconds == 9, "missing caller prevents edit" );
			check.True( door.WireInto( "Open" ) == before && output.WireInto( "A" ) == after, "same two wire objects" );
			check.True( root.GetComponent<CircuitFadingDoor>() == door && prop.IsValid(), "original prop and attachment" );
		}
		finally
		{
			policy.SpawnsPerSecond = rate;
			rig.Dispose();
		}
		return check.Result();
	}
}
