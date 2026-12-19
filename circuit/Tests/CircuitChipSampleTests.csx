/// <summary>
/// The three sample chips run end to end on the host: the counter counts wired presses, the
/// hologram spinner keeps a hologram turning above it, and the chat command reacts only to its
/// owner's commands and hides them.
/// </summary>
public static class CircuitChipSampleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var origin = new Vector3( 1800, 2600, 2400 );
		try
		{
			foreach ( var name in CircuitChipSamples.Names )
			{
				check.True( CircuitChipSamples.Find( name ) is not null, $"sample {name} is listed" );
				check.Equal( "", CircuitChipTestRig.Errors( CircuitChipSamples.Find( name ) ), $"sample {name} compiles" );
			}

			check.Equal( CircuitChipSamples.CounterPorts, CircuitChipCompiler.Compile( CircuitChipSamples.Counter ).PortSpec, "CounterPorts matches the counter's ports" );

			var counter = rig.Chip( CircuitChipSamples.Counter, origin );
			var up = rig.Circuit.Spawn( "gate.add" );
			check.True( rig.Circuit.Wire( up, "Out", counter, "Up" ) is null, "a gate wires into the counter's Up" );
			rig.Circuit.Feed( up, "A", 1.0 );
			rig.Run( 1 );
			rig.Circuit.Feed( up, "A", 0.0 );
			rig.Run( 1 );
			rig.Circuit.Feed( up, "A", 1.0 );
			rig.Run( 1 );
			check.Equal( 2.0, CircuitTestRig.Number( counter, "Count" ), "two presses count 2" );
			rig.Circuit.Feed( counter, "Down", 1.0 );
			check.Equal( 1.0, CircuitTestRig.Number( counter, "Count" ), "Down counts back" );
			rig.Circuit.Feed( counter, "Reset", 1.0 );
			check.Equal( 0.0, CircuitTestRig.Number( counter, "Count" ), "Reset" );

			var spinner = rig.Chip( CircuitChipSamples.Spinner, origin );
			rig.Circuit.Feed( spinner, "Speed", 90.0 );
			var hologram = CircuitChipTestRig.Runtime( spinner ).Holograms.Get( 1 );
			check.True( hologram.IsValid(), "the spinner makes a hologram" );
			var start = hologram.WorldRotation.Angles().yaw;
			rig.Run( 10, 0.05f );
			var turned = Math.Abs( Angles.NormalizeAngle( hologram.WorldRotation.Angles().yaw - start ) );
			check.Near( 45f, turned, 2f, "and turns it at Speed degrees per second" );
			check.True( hologram.WorldPosition.z > origin.z, "above the chip" );
			var gap = Angles.NormalizeAngle( (float)CircuitTestRig.Number( spinner, "Angle" ) - hologram.WorldRotation.Angles().yaw );
			check.Near( 0f, gap, 0.5f, "the Angle output follows it" );

			var chat = rig.Chip( CircuitChipSamples.Chat, origin );
			check.True( CircuitChipSystem.Chat( chat, Connection.Local, "!on" ), "the owner's command is hidden" );
			check.Equal( 1.0, CircuitTestRig.Number( chat, "Light" ), "!on turns the light on" );
			check.True( CircuitChipTestRig.Runtime( chat ).Printed.Contains( "Light on" ), "and tells the owner" );
			CircuitChipSystem.Chat( chat, Connection.Local, "!say hello world" );
			check.Equal( "hello world", CircuitTestRig.Text( chat, "Said" ), "!say sets Said" );
			check.True( !CircuitChipSystem.Chat( chat, Connection.Local, "just talking" ), "other messages show" );
			CircuitChipSystem.Chat( chat, Connection.Local, "!off" );
			check.Equal( 0.0, CircuitTestRig.Number( chat, "Light" ), "!off" );
			check.True( !CircuitChipSystem.Chat( chat, null, "!on" ), "someone else's command does nothing" );
			check.Equal( 0.0, CircuitTestRig.Number( chat, "Light" ), "the light stays off" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
