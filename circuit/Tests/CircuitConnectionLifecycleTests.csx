/// <summary>Admission, zero-valued ownership, disconnected claims, and external wire survival.</summary>
public static class CircuitConnectionLifecycleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var cap = policy.MaxMembersPerChannel;
		try
		{
			var a = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
			var b = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
			var c = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
			var zero = (CircuitConstant)rig.Spawn( "input.constant" );
			a.Channel = b.Channel = c.Channel = 8491;
			rig.Run( 1, 0.02f );
			check.True( rig.Wire( zero, "Out", a, "A" ) is null, "wire zero" );
			rig.Feed( b, "A", 27.0 );
			rig.Feed( b, "B", 12.0 );
			check.True( b.Conflicts.Contains( "A" ) && !b.Conflicts.Contains( "B" ), "slot-local collision on wired zero" );
			check.True( c.Output( "OutA" ).Number == 0 && c.Output( "OutB" ).Number == 12, "independent slots" );
			CircuitWiring.Unlink( Connection.Local, a, "A" );
			rig.Run( 1, 0.02f );
			check.True( c.Output( "OutA" ).Number == 0, "no silent takeover" );
			rig.Feed( b, "A", 28.0 );
			check.True( b.Conflicts == "" && c.Output( "OutA" ).Number == 28, "deliberate reclaim" );
			b.Channel = 8492;
			rig.Run( 2, 0.02f );
			check.True( c.Output( "OutA" ).Number == 0 && c.Output( "OutB" ).Number == 0, "retune resets both slots" );

			policy.MaxMembersPerChannel = 2;
			b.Channel = 8491;
			rig.Feed( b, "D", 44.0 );
			check.True( CircuitBus.IsWaiting( b ) && c.Output( "OutD" ).Number == 0, "waiting sender is silent" );
			a.GameObject.Enabled = false;
			rig.Run( 2, 0.02f );
			check.True( !CircuitBus.IsWaiting( b ) && c.Output( "OutD" ).Number == 44, "admission sends latest input" );
			b.GameObject.DestroyImmediate();
			rig.Run( 2, 0.02f );
			check.True( c.Output( "OutD" ).Number == 0, "sender deletion clears output" );
			policy.MaxMembersPerChannel = cap;

			var native = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
			native.Channel = 8491;
			var stamp = new GameObject( native.GameObject, true, "link" ).AddComponent<ManualLink>();
			stamp.SignalSource = zero;
			stamp.SignalTarget = native;
			stamp.SignalOutputId = "Out";
			stamp.SignalInputId = "C";
			native.C = 0;
			rig.Run( 1, 0.02f );
			rig.Feed( c, "C", 15.0 );
			check.True( c.Conflicts.Contains( "C" ), "stamped native zero claims C" );
			stamp.GameObject.DestroyImmediate();
			rig.Run( 1, 0.02f );
			rig.Feed( c, "C", 16.0 );
			check.True( !c.Conflicts.Contains( "C" ) && native.Output( "OutC" ).Number == 16, "native detach frees C" );

			var origin = new Vector3( -6700, 6100, 2800 );
			var socket = (CircuitDataSocket)rig.Spawn( "comms.socket", origin );
			var plug = (CircuitDataPlug)rig.Spawn( "comms.plug", origin + Vector3.Up * 70 );
			socket.Weld = false;
			socket.Range = 12;
			check.True( !socket.Connect( plug ), "direct connect checks distance" );
			rig.Feed( socket, "Eject", true );
			plug.WorldPosition = origin + Vector3.Up * 5;
			check.True( !socket.Connect( plug ), "direct connect respects eject" );
			zero.Value = 9;
			zero.RunEvaluate();
			var sink = rig.Spawn( "gate.negate" );
			check.True( rig.Wire( zero, "Out", plug, "A" ) is null && rig.Wire( socket, "OutA", sink, "A" ) is null, "external wires" );
			rig.Feed( socket, "Eject", false );
			check.True( socket.Connect( plug ) || socket.Plug == plug, "pair" );
			rig.Feed( socket, "D", -4.0 );
			rig.Run( 2, 0.02f );
			check.True( sink.Output( "Out" ).Number == -9 && plug.Output( "OutD" ).Number == -4, "both directions live" );
			rig.Feed( socket, "Eject", true );
			rig.Run( 1, 0.02f );
			check.True( sink.Output( "Out" ).Number == 0 && plug.Output( "OutD" ).Number == 0, "both ends reset" );
			check.True( plug.IsWired( "A" ) && sink.IsWired( "A" ), "external wires retained" );
		}
		finally
		{
			policy.MaxMembersPerChannel = cap;
			rig.Dispose();
		}
		return check.Result();
	}
}
