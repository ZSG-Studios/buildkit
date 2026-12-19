/// <summary>
/// The comms components' host logic: wireless radios on owner and shared channels, the channel
/// bus they ride on, and data plugs and sockets connecting, carrying values and letting go.
/// </summary>
public static class CircuitCommsComponentTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		try
		{
			Radio( check, rig );
			Bus( check, rig );

			// Plugging in, with the socket's scan rate off; then the rate itself.
			limits.SocketScansPerSecond = 0;
			PlugAndSocket( check, rig );
			limits.SocketScansPerSecond = new CircuitComponentLimits().SocketScansPerSecond;
			SocketRate( check, rig );
		}
		finally
		{
			limits.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	// An unplugged socket looks for plugs at most SocketScansPerSecond times a second, through the
	// registry of enabled plugs (not a walk of the scene).
	static void SocketRate( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( -500, 500, 2500 );
		var socket = (CircuitDataSocket)rig.Spawn( "comms.socket", origin );
		var plug = (CircuitDataPlug)rig.Spawn( "comms.plug", origin + new Vector3( 40, 0, 0 ) );
		socket.Range = 16;
		socket.Weld = false;
		check.True( CircuitDataPlug.All().Contains( plug ), "an enabled plug is in the registry" );

		rig.Run( 1, 0.1f );
		plug.WorldPosition = origin + new Vector3( 10, 0, 0 );
		rig.Run( 3, 0.1f );
		check.True( socket.Plug is null, "a socket that just looked doesn't look again in the same moment" );
		check.True( socket.Nearest() == plug, "though the plug is in range" );

		plug.GameObject.Enabled = false;
		check.True( !CircuitDataPlug.All().Contains( plug ), "a disabled plug leaves the registry" );
	}

	static void Radio( CircuitCheck check, CircuitTestRig rig )
	{
		var sender = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
		var receiver = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
		sender.Channel = 5;
		receiver.Channel = 5;
		rig.Run( 1, 0.1f );
		check.Equal( "radio:-:5", receiver.Joined, "an unowned radio is on its owner-less channel" );

		rig.Feed( sender, "A", 12.0 );
		rig.Feed( sender, "D", -3.0 );
		check.Equal( 12.0, CircuitTestRig.Number( receiver, "OutA" ), "A arrives on the other radio's OutA" );
		check.Equal( -3.0, CircuitTestRig.Number( receiver, "OutD" ), "and D on OutD" );
		check.Equal( 0.0, CircuitTestRig.Number( sender, "OutA" ), "a radio doesn't hear itself" );

		rig.Feed( receiver, "B", 4.0 );
		check.Equal( 4.0, CircuitTestRig.Number( sender, "OutB" ), "it works both ways" );

		var late = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
		late.Channel = 5;
		rig.Run( 1, 0.1f );
		check.Equal( 12.0, CircuitTestRig.Number( late, "OutA" ), "a radio tuning in hears the latest values" );

		receiver.Channel = 6;
		rig.Run( 1, 0.1f );
		check.Equal( 0.0, CircuitTestRig.Number( receiver, "OutA" ), "another channel forgets what the old one said" );
		rig.Feed( sender, "A", 13.0 );
		check.Equal( 0.0, CircuitTestRig.Number( receiver, "OutA" ), "and doesn't hear it any more" );

		Ownable.Set( late.GameObject, Connection.Local );
		rig.Run( 1, 0.1f );
		check.Equal( "radio:" + Connection.Local.Id + ":5", late.Joined, "an owned radio is on its owner's channel" );
		rig.Feed( sender, "A", 14.0 );
		check.True( CircuitTestRig.Number( late, "OutA" ) != 14, "so it doesn't hear other people's radios" );

		late.Shared = true;
		sender.Shared = true;
		rig.Run( 1, 0.1f );
		check.Equal( "radio:*:5", late.Joined, "a shared radio is on the public channel" );
		rig.Feed( sender, "A", 15.0 );
		check.Equal( 15.0, CircuitTestRig.Number( late, "OutA" ), "where everyone's shared radios meet" );

		sender.Channel = 0;
		check.Equal( 1, sender.Channel, "channels are clamped to 1-9999" );

		sender.GameObject.Enabled = false;
		check.True( sender.Joined is null, "a disabled radio leaves" );
		CircuitBus.Step();
		check.Equal( 0.0, CircuitTestRig.Number( late, "OutA" ), "and what it said is forgotten" );
		sender.GameObject.Enabled = true;
	}

	static void Bus( CircuitCheck check, CircuitTestRig rig )
	{
		var a = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
		var b = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
		a.Channel = 77;
		b.Channel = 77;
		rig.Run( 1, 0.1f );

		CircuitBus.Send( b, "radio:-:78", "A", CircuitValue.Of( 9.0 ) );
		check.Equal( 0.0, CircuitTestRig.Number( a, "OutA" ), "the bus refuses a send to a channel the sender isn't on" );
		CircuitBus.Send( b, "radio:-:77", "A", CircuitValue.Of( 9.0 ) );
		check.Equal( 9.0, CircuitTestRig.Number( a, "OutA" ), "and delivers one to its own" );
		check.True( CircuitBus.Others( "radio:-:77", a ).Contains( b ), "Others lists the rest of the channel" );

		CircuitBus.Leave( b );
		check.Equal( 9.0, CircuitTestRig.Number( a, "OutA" ), "a leaver's slots are reset at the next step, not at once" );
		CircuitBus.Step();
		check.Equal( 0.0, CircuitTestRig.Number( a, "OutA" ), "a leaver's slots go back to default" );
		check.True( !CircuitBus.Others( "radio:-:77", a ).Contains( b ), "and it's off the channel" );
	}

	static void PlugAndSocket( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( 500, 500, 2500 );
		var socket = (CircuitDataSocket)rig.Spawn( "comms.socket", origin );
		var plug = (CircuitDataPlug)rig.Spawn( "comms.plug", origin + new Vector3( 40, 0, 0 ) );
		socket.Range = 16;
		socket.Weld = false;

		rig.Run( 1, 0.1f );
		check.True( !CircuitTestRig.Bool( socket, "Connected" ), "a plug out of range stays out" );

		plug.WorldPosition = origin + new Vector3( 10, 0, 0 );
		rig.Run( 1, 0.1f );
		check.True( socket.Plug == plug && plug.Socket == socket, "a plug within range plugs in" );
		check.True( CircuitTestRig.Bool( socket, "Connected" ) && CircuitTestRig.Bool( plug, "Connected" ), "both ends say so" );

		rig.Feed( plug, "A", 6.0 );
		rig.Run( 1, 0.1f );
		check.Equal( 6.0, CircuitTestRig.Number( socket, "OutA" ), "the plug's A comes out of the socket" );
		rig.Feed( socket, "C", 8.0 );
		check.Equal( 8.0, CircuitTestRig.Number( plug, "OutC" ), "and the socket's C out of the plug" );

		var other = (CircuitDataSocket)rig.Spawn( "comms.socket", origin + new Vector3( 12, 0, 0 ) );
		rig.Run( 1, 0.1f );
		check.True( other.Plug is null, "a plugged-in plug isn't taken by another socket" );
		other.GameObject.Enabled = false;

		rig.Feed( socket, "Eject", true );
		check.True( socket.Plug is null && plug.Socket is null, "Eject lets go" );
		check.True( !CircuitTestRig.Bool( plug, "Connected" ) && CircuitTestRig.Number( plug, "OutC" ) == 0, "and the plug goes quiet" );
		rig.Run( 1, 0.1f );
		check.True( socket.Plug is null, "while Eject is on it doesn't take it back" );

		rig.Feed( socket, "Eject", false );
		rig.Run( 1, 0.1f );
		check.True( socket.Plug == plug, "it does once Eject is off" );

		plug.WorldPosition = origin + new Vector3( 100, 0, 0 );
		rig.Run( 1, 0.1f );
		check.True( socket.Plug is null && !CircuitTestRig.Bool( socket, "Connected" ), "pulled beyond twice its range, it lets go" );

		plug.WorldPosition = origin + new Vector3( 5, 0, 0 );
		rig.Run( 1, 0.1f );
		plug.GameObject.Enabled = false;
		rig.Run( 1, 0.1f );
		check.True( socket.Plug is null, "a plug that goes away is let go" );

		var body = rig.Object( "circuit_test_plug_prop", origin + new Vector3( 5, 0, 0 ) );
		body.AddComponent<BoxCollider>().Scale = new Vector3( 4 );
		body.AddComponent<Rigidbody>().Gravity = false;
		var welded = (CircuitDataPlug)body.AddComponent<CircuitDataPlug>();
		socket.Weld = true;
		rig.Run( 1, 0.1f );
		check.True( socket.Plug == welded && socket.Hold.IsValid(), "with Weld set, the plug's prop is welded in" );
		rig.Feed( socket, "Eject", true );
		check.True( socket.Hold is null, "and let go on eject" );

		// Only plugs its owner has access to.
		Ownable.Set( body, Connection.Local );
		check.True( socket.Nearest() is null && !socket.Connect( welded ), "an owned plug isn't taken by a socket nobody owns" );
		Ownable.Set( socket.GameObject, Connection.Local );
		check.True( socket.Nearest() == welded, "but is by its owner's socket" );
	}
}
