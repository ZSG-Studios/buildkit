/// <summary>
/// The server script installs every host hook, and the hooks reach the host code.
/// </summary>
public static class CircuitHostTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var hooks = CircuitHost.Hooks();
		check.True( hooks.Attach is not null, "Attach hook" );
		check.True( hooks.Detach is not null, "Detach hook" );
		check.True( hooks.OutputChanged is not null, "OutputChanged hook" );
		check.True( hooks.InputChanged is not null, "InputChanged hook" );
		check.True( hooks.Tick is not null, "Tick hook" );
		check.True( hooks.Link is not null, "Link hook" );
		check.True( hooks.Unlink is not null, "Unlink hook" );
		check.True( hooks.Spawn is not null, "Spawn hook" );

		var rig = new CircuitTestRig();
		try
		{
			var a = rig.Spawn( "gate.add" );
			var b = rig.Spawn( "gate.negate" );
			var linked = hooks.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = a, Output = "Out", Target = b, Input = "A" } );
			check.True( linked.Ok && linked.Object.IsValid(), "Link hook wires" );
			rig.Feed( a, "A", 1.0 );
			check.Equal( -1.0, CircuitTestRig.Number( b ), "through the hook-made wire" );
			check.True( hooks.Unlink( Connection.Local, b, "A" ) is null, "Unlink hook unwires" );
			check.Equal( "circuit.refuse.no_wire", hooks.Unlink( Connection.Local, b, "A" ), "Unlink hook refuses" );

			var spawned = hooks.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = new Transform( Vector3.Zero ) } );
			rig.Keep( spawned.Object );
			check.True( spawned.Ok, "Spawn hook spawns" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
