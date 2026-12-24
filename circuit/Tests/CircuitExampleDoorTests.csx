/// <summary>The door example: pressing the button opens the panel, pressing again closes it.</summary>
public static class CircuitExampleDoorTests
{
	public static string Run()
	{
		var rig = new CircuitExampleRig();
		var check = rig.Check;
		var policy = CircuitPolicy.Current();
		var most = policy.MaxComponentsPerPlayer;
		try
		{
			// A player at their part limit gets nothing, not a half-built example.
			policy.MaxComponentsPerPlayer = Math.Max( 1, CircuitLimits.Owned( Connection.Local ) + 1 );
			CircuitExamples.Spawn( CircuitExamples.DoorButton );
			check.Equal( "circuit.refuse.component_limit", CircuitExampleBuilder.Instance.LastRefusal, "the part limit applies" );
			check.Equal( 0, CircuitExampleBuilder.Instance.Last.Count, "nothing is left behind" );
			policy.MaxComponentsPerPlayer = most;

			// No room: with something solid where the panels would go, nothing is placed.
			var blocker = new GameObject( true, "example_test_blocker" );
			blocker.WorldPosition = Player.FindForConnection( Connection.Local ).WorldPosition + Vector3.Up * 200f;
			blocker.AddComponent<BoxCollider>().Scale = new Vector3( 600, 600, 600 );
			CircuitLimits.Reset();
			CircuitExamples.Spawn( CircuitExamples.DoorButton );
			check.Equal( "circuit.example.no_room", CircuitExampleBuilder.Instance.LastRefusal, "a blocked spot is refused" );
			check.Equal( 0, CircuitExampleBuilder.Instance.Last.Count, "nothing is left in the blocker" );
			blocker.DestroyImmediate();

			if ( !rig.Place( CircuitExamples.DoorButton ) ) return rig.Finish();
			var button = rig.Part( "Door button" ) as CircuitButton;
			var door = rig.Objects.Select( go => go.GetComponent<CircuitFadingDoor>() ).FirstOrDefault( x => x.IsValid() );
			check.True( button.IsValid() && door.IsValid(), "a button and a fading door" );
			if ( !button.IsValid() || !door.IsValid() ) return rig.Finish();
			check.True( door.WireInto( "Open" )?.Source == button, "the button is wired to the door" );
			CircuitExampleRig.Run();
			check.True( !door.IsOpen, "the door starts closed" );
			rig.Press( button );
			rig.Release( button );
			check.True( door.IsOpen, "a press opens the door" );
			var panel = door.GameObject.GetComponent<Rigidbody>();
			check.True( panel.IsValid() && panel.PhysicsBody?.Enabled == false, "the open panel can be walked through" );
			rig.Press( button );
			rig.Release( button );
			check.True( !door.IsOpen, "the next press closes it" );
			check.True( panel.IsValid() && panel.PhysicsBody?.Enabled == true, "the closed panel is solid again" );
		}
		finally { policy.MaxComponentsPerPlayer = most; }
		return rig.Finish();
	}
}
