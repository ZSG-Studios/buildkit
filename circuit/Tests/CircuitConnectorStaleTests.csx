/// <summary>Connector pairing can change without changing a single external wire.</summary>
public static class CircuitConnectorStaleTests
{
	const string Preview = "circuit.refuse.confirm_change";

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || CircuitHost.Hooks().Host is null ) return "local host edit hook required";
		var limit = CircuitPolicy.Current().SpawnsPerSecond;
		if ( limit > 0 && limit < 8 ) return "requires eight host edits in the normal test window";
		var check = new CircuitCheck();
		// Neighbouring harness fixtures share the same simulated instant. Keep all eight
		// calls together in one ordinary window, including the fresh positive control.
		var window = CircuitLimits.Spawns();
		window.Clear();
		try
		{
			Trial( check, caller, "peer swap", 0 );
			Trial( check, caller, "new pair", 1 );
			Trial( check, caller, "new weld", 2 );
		}
		finally
		{
			CircuitNativeResetPreview.Cancel( caller );
			window.Clear();
		}
		return check.Result();
	}

	static GameObject Body( CircuitTestRig rig, Connection caller, string entry, Vector3 at )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = caller, Entry = entry,
			Surface = new Transform( at, Rotation.Identity ) } );
		if ( !result.Ok ) return null;
		var root = rig.Keep( result.Object );
		Ownable.Set( root, caller );
		root.Enabled = true;
		return root;
	}

	static void Trial( CircuitCheck check, Connection caller, string label, int index )
	{
		var rig = new CircuitTestRig();
		try
		{
			var at = new Vector3( -6800, 4100 + index * 400, 3900 );
			var a = Body( rig, caller, "comms.plug", at );
			var b = Body( rig, caller, "comms.socket", at + Vector3.Left * 36f );
			if ( !a.IsValid() || !b.IsValid() ) { check.True( false, label + " bodies" ); return; }
			var plug = a.GetComponent<CircuitDataPlug>();
			var socket = b.GetComponent<CircuitDataSocket>();
			var swap = index == 0;
			var newPair = index == 1;
			var welded = index == 2;
			socket.Range = 64;
			socket.Weld = welded;
			plug.Accept( "A", CircuitValue.Of( 13.0 ) );
			socket.Accept( "D", CircuitValue.Of( -5.0 ) );
			if ( !newPair && !socket.Connect( plug ) ) { check.True( false, label + " initial pairing" ); return; }
			var first = socket;
			var oldWeld = socket.Hold;
			check.True( oldWeld.IsValid() == welded && (newPair ? socket.Plug is null && plug.Socket is null :
				socket.Plug == plug && plug.Socket == socket), label + " initial state" );
			CircuitComponent target = swap ? (CircuitComponent)plug : (CircuitComponent)socket;
			var root = target.GameObject;
			var pose = root.WorldTransform;
			var original = target.CatalogId;
			var revision = target.WireRevision;
			var applications = 0;
			var edit = CircuitHost.Hooks().Edit;
			var request = new CircuitEditRequest { Target = target, Caller = caller, Scale = 1f,
				Entry = swap ? "comms.socket" : "comms.plug",
				Hooks = new CircuitPlaceHooks { Apply = ( part, settings ) => { applications++; } } };
			var reason = edit( request );
			check.Equal( Preview, reason, label + " preview" );
			if ( reason != Preview ) return;
			check.True( request.LossRows == "" && applications == 0 && socket.Hold == oldWeld &&
				(newPair ? socket.Plug is null && plug.Socket is null : socket.Plug == plug && plug.Socket == socket),
				label + " no wire loss or preview mutation" );

			// No tick, repositioning, setting edit or wire edit between preview and confirmation.
			if ( !newPair ) socket.Release();
			if ( swap )
			{
				var replacement = Body( rig, caller, "comms.socket", at - Vector3.Left * 36f );
				if ( !replacement.IsValid() ) { check.True( false, label + " second socket" ); return; }
				socket = replacement.GetComponent<CircuitDataSocket>();
				socket.Range = 64;
				socket.Weld = false;
				socket.Accept( "D", CircuitValue.Of( -5.0 ) );
			}
			if ( !socket.Connect( plug ) ) { check.True( false, label + " changed pairing" ); return; }
			var hold = socket.Hold;
			var joint = hold.IsValid() ? hold.GetComponent<FixedJoint>() : null;
			check.True( welded ? oldWeld != hold && (!oldWeld.IsValid() || oldWeld.IsDestroyed) &&
				joint.IsValid() && joint.Body == a : hold is null, label + " changed state established" );
			check.True( !swap || (first != socket && first.Plug is null && first.Hold is null), label + " old peer released" );
			var signature = CircuitNativeReset.Signature( target );
			check.True( !string.IsNullOrEmpty( signature ) && target.WireRevision == revision &&
				target.Wires.Count == 0 && string.IsNullOrEmpty( target.WireEnds ) &&
				plug.Output( "OutD" ).Number == -5 && socket.Output( "OutA" ).Number == 13, label + " live before stale click" );
			request.Confirmed = true;
			reason = edit( request );
			var refused = reason == Preview || reason == "circuit.refuse.stale_preview";
			check.True( refused, label + " stale confirmation must refuse, got " + (reason ?? "commit") );
			if ( !refused ) return;
			check.True( applications == 0 && target.IsValid() && target.Active && target.GameObject == root &&
				target.CatalogId == original && target.Owner == caller && root.WorldPosition == pose.Position &&
				root.WorldRotation == pose.Rotation && root.WorldScale == pose.Scale && target.WireRevision == revision &&
				CircuitNativeReset.Signature( target ) == signature && plug.Socket == socket && socket.Plug == plug &&
				plug.Output( "Connected" ).IsOn && socket.Output( "Connected" ).IsOn &&
				plug.Output( "OutD" ).Number == -5 && socket.Output( "OutA" ).Number == 13 &&
				socket.Hold == hold && (!welded || (hold.IsValid() && !hold.IsDestroyed &&
					hold.GetComponent<FixedJoint>() == joint && joint.Body == a)), label + " stale refusal preserved live pair" );

			if ( !welded ) return;
			request.Confirmed = false;
			check.Equal( Preview, edit( request ), "fresh preview after weld replacement" );
			check.True( request.LossRows == "" && applications == 0 && socket.Hold == hold && plug.Socket == socket,
				"fresh preview preserves replacement weld" );
			request.Confirmed = true;
			check.Equal( null, edit( request ), "fresh confirmation succeeds" );
			var fresh = root.GetComponent<CircuitDataPlug>();
			check.True( applications > 0 && fresh.IsValid() && fresh.Active && fresh.Owner == caller &&
				fresh.GameObject == root && fresh.CatalogId == "comms.plug" && !fresh.Output( "Connected" ).IsOn &&
				plug.Active && plug.Socket is null && !plug.Output( "Connected" ).IsOn && plug.Output( "OutD" ).Number == 0 &&
				(!hold.IsValid() || hold.IsDestroyed), "fresh confirmation releases only the current pair and weld" );
		}
		finally
		{
			CircuitNativeResetPreview.Cancel( caller );
			rig.Dispose();
		}
	}
}
