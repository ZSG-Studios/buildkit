/// <summary>Host connector losses are independent of wire rows, even on an otherwise empty pair.</summary>
public static class CircuitConnectorPairTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || CircuitHost.Hooks().Host is null )
			return "local host edit hook required";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var window = CircuitLimits.Spawns();
		// The harness shares a simulated instant. Use one normal window for both bodies and all edits.
		window.Clear();
		try
		{
			var at = new Vector3( -6800, 6200, 3900 );
			var left = Body( rig, caller, "comms.plug", at );
			var right = Body( rig, caller, "comms.socket", at + Vector3.Left * 36f );
			if ( !left.IsValid() || !right.IsValid() ) return "connector pair bodies required";
			var plug = left.GetComponent<CircuitDataPlug>();
			var socket = right.GetComponent<CircuitDataSocket>();
			if ( !plug.IsValid() || !socket.IsValid() ) return "connector components required";
			socket.Range = 64;
			socket.Weld = false;
			if ( socket.Plug is not null || plug.Socket is not null || socket.Hold is not null )
				return "expected initially unpaired connectors";
			Preview( check, caller, plug, socket, false, 0, "unpaired" );

			if ( !socket.Connect( plug ) || socket.Hold is not null ) return "expected real pair without weld";
			Preview( check, caller, plug, socket, true, 1, "automatic pair" );
			Settings( check, caller, plug, socket, 72, "unwelded settings" );

			socket.Release();
			socket.Weld = true;
			if ( !socket.Connect( plug ) || !socket.Hold.IsValid() ) return "expected real pairing weld";
			var hold = socket.Hold;
			var joint = hold.GetComponent<FixedJoint>();
			if ( !joint.IsValid() || !joint.Active || joint.Body != left || hold.Parent != right )
				return "expected socket child joint to the plug body";
			Preview( check, caller, plug, socket, false, 2, "pair and weld" );
			Settings( check, caller, plug, socket, 80, "welded settings" );

			// Break only fixture-owned references. No ticks or automatic repair before the host checks.
			try
			{
				plug.Socket = null;
				Preview( check, caller, plug, socket, false, -1, "socket with nonreciprocal plug" );
				Preview( check, caller, plug, socket, true, -1, "plug with reverse-only socket" );
				socket.Plug = null;
				Preview( check, caller, plug, socket, false, -1, "orphaned pairing weld" );
			}
			finally
			{
				socket.Plug = plug;
				plug.Socket = socket;
			}
			check.True( socket.Hold == hold && hold.IsValid() && !hold.IsDestroyed && joint.IsValid() &&
				joint.Active && joint.Body == left && hold.Parent == right, "rejections preserved the exact pairing weld" );
		}
		finally
		{
			CircuitNativeResetPreview.Cancel( caller );
			rig.Dispose();
			window.Clear();
		}
		return check.Result();
	}

	static GameObject Body( CircuitTestRig rig, Connection caller, string id, Vector3 at )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = caller, Entry = id,
			Surface = new Transform( at, Rotation.Identity ) } );
		if ( !result.Ok ) return null;
		var root = rig.Keep( result.Object );
		Ownable.Set( root, caller );
		root.Enabled = true;
		return root;
	}

	static void Preview( CircuitCheck check, Connection caller, CircuitDataPlug plug, CircuitDataSocket socket,
		bool editPlug, int expected, string label )
	{
		var beforePlug = socket.Plug;
		var beforeSocket = plug.Socket;
		var beforeHold = socket.Hold;
		var applications = 0;
		var request = new CircuitEditRequest
		{
			Caller = caller, Target = editPlug ? (CircuitComponent)plug : socket,
			Entry = editPlug ? "comms.socket" : "comms.plug", Scale = 1f,
			PairLoss = 9, LossRows = "stale",
			Hooks = new CircuitPlaceHooks { Apply = ( part, data ) => { applications++; } }
		};
		var issue = CircuitHost.Hooks().Edit( request );
		if ( expected < 0 )
		{
			check.Equal( "circuit.refuse.stale_preview", issue, label + " refusal" );
			check.True( request.PairLoss == 0 && request.LossRows is null, label + " no usable receipt" );
		}
		else
		{
			check.Equal( "circuit.refuse.confirm_change", issue, label + " confirmation required" );
			check.Equal( expected, request.PairLoss, label + " pair loss" );
			check.Equal( "", request.LossRows, label + " exact zero wire rows" );
		}
		check.True( applications == 0 && plug.Active && socket.Active && plug.Wires.Count == 0 && socket.Wires.Count == 0 &&
			socket.Plug == beforePlug && plug.Socket == beforeSocket && socket.Hold == beforeHold,
			label + " host left both sides unchanged" );
		CircuitNativeResetPreview.Cancel( caller );
	}

	static void Settings( CircuitCheck check, Connection caller, CircuitDataPlug plug, CircuitDataSocket socket,
		int range, string label )
	{
		var hold = socket.Hold;
		var welded = socket.Weld;
		var applications = 0;
		var settings = "{\"Range\":" + range + "}";
		var request = new CircuitEditRequest
		{
			Caller = caller, Target = socket, Entry = "comms.socket", Scale = 1f, Settings = settings,
			PairLoss = 2, LossRows = "stale",
			Hooks = new CircuitPlaceHooks { Apply = ( part, data ) =>
			{
				if ( part == socket && data == settings ) socket.Range = range;
				applications++;
			} }
		};
		check.Equal( null, CircuitHost.Hooks().Edit( request ), label + " succeeds without confirmation" );
		check.True( request.PairLoss == 0 && request.LossRows is null && applications == 1 && socket.Range == range,
			label + " no loss and applied once" );
		check.True( socket.Plug == plug && plug.Socket == socket && socket.Weld == welded && socket.Hold == hold &&
			(hold is null || (hold.IsValid() && !hold.IsDestroyed)) && socket.Output( "Connected" ).IsOn &&
			plug.Output( "Connected" ).IsOn, label + " preserves active pair and joint identity" );
	}
}
