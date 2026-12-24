/// <summary>Confirm either connector mode change while a real pair is carrying both directions.</summary>
public static class CircuitConnectorModeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || CircuitHost.Hooks().Host is null )
			return "local host edit hook required";
		Change( check, caller, true );
		Change( check, caller, false );
		return check.Result();
	}

	static GameObject Body( CircuitTestRig rig, Connection caller, string id, Vector3 at, GameObject anchor )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = caller, Entry = id,
			Surface = new Transform( at, Rotation.Identity ), WeldTo = anchor } );
		if ( !result.Ok ) return null;
		var root = rig.Keep( result.Object );
		Ownable.Set( root, caller );
		root.Enabled = true;
		return root;
	}

	static void Change( CircuitCheck check, Connection caller, bool changePlug )
	{
		var rig = new CircuitTestRig();
		var label = changePlug ? "Plug to Socket " : "Socket to Plug ";
		try
		{
			var origin = new Vector3( -6700, changePlug ? 5400 : 5900, 3800 );
			var anchor = rig.Object( "connector_test_mount", origin + Vector3.Up * 96f );
			anchor.AddComponent<BoxCollider>().Scale = new Vector3( 4 );
			anchor.AddComponent<Rigidbody>().MotionEnabled = false;
			Ownable.Set( anchor, caller );
			var left = Body( rig, caller, "comms.plug", origin, changePlug ? anchor : null );
			var right = Body( rig, caller, "comms.socket", origin + Vector3.Left * 36f, changePlug ? null : anchor );
			if ( !left.IsValid() || !right.IsValid() ) { check.True( false, label + "spawn" ); return; }
			var plug = left.GetComponent<CircuitDataPlug>();
			var socket = right.GetComponent<CircuitDataSocket>();
			socket.Range = 64f;
			socket.Weld = true;
			CircuitComponent edited = changePlug ? (CircuitComponent)plug : (CircuitComponent)socket;
			CircuitComponent kept = changePlug ? (CircuitComponent)socket : (CircuitComponent)plug;
			var root = edited.GameObject;
			var mount = root.GetComponent<FixedJoint>();
			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			var other = (CircuitConstant)rig.Spawn( "input.constant" );
			var sink = rig.Spawn( "gate.add" );
			var otherSink = rig.Spawn( "gate.add" );
			Ownable.Set( source.GameObject, caller );
			Ownable.Set( other.GameObject, caller );
			Ownable.Set( sink.GameObject, caller );
			Ownable.Set( otherSink.GameObject, caller );
			source.Value = 19;
			other.Value = -7;
			check.Equal( null, rig.Wire( source, "Out", edited, "A" ), label + "edited incoming" );
			check.Equal( null, rig.Wire( edited, "OutD", sink, "A" ), label + "edited outgoing" );
			check.Equal( null, rig.Wire( other, "Out", kept, "D" ), label + "retained incoming" );
			check.Equal( null, rig.Wire( kept, "OutA", otherSink, "A" ), label + "retained outgoing" );
			if ( !socket.Connect( plug ) && socket.Plug != plug ) { check.True( false, label + "connect" ); return; }
			rig.Run( 2, 0.02f );
			var weld = socket.Hold;
			if ( !weld.IsValid() || !mount.IsValid() ) { check.True( false, label + "two joints required" ); return; }
			var pairJoint = weld.GetComponent<FixedJoint>();
			check.True( pairJoint.IsValid() && pairJoint != mount && pairJoint.Body == (changePlug ? anchor : left) &&
				weld.Parent == (changePlug ? right : anchor) && mount.Body == anchor, label + "distinct joint bodies" );
			var incoming = edited.WireInto( "A" );
			var outgoing = sink.WireInto( "A" );
			var retainedIn = kept.WireInto( "D" );
			var retainedOut = otherSink.WireInto( "A" );
			if ( incoming is null || outgoing is null || retainedIn is null || retainedOut is null )
			{ check.True( false, label + "all four live wires required" ); return; }
			var ends = edited.WireEnds;
			var retainedEnds = kept.WireEnds;
			var retainedRevision = kept.WireRevision;
			var sinkRevision = otherSink.WireRevision;
			var pose = root.WorldTransform;
			var applications = 0;
			var request = new CircuitEditRequest { Caller = caller, Target = edited, Entry = kept.CatalogId, Scale = 1f,
				Hooks = new CircuitPlaceHooks { Apply = ( part, data ) => { applications++; } } };
			var edit = CircuitHost.Hooks().Edit;
			var lostIn = $"input.constant [{source.GameObject.Id}].Out → {edited.CatalogId} [{root.Id}].A";
			var lostOut = $"{edited.CatalogId} [{root.Id}].OutD → gate.add [{sink.GameObject.Id}].A";
			for ( int pass = 0; pass < 2; pass++ )
			{
				check.Equal( "circuit.refuse.confirm_change", edit( request ), label + "preview " + pass );
				check.Equal( 2, CircuitEditPreview.RowCount( request.LossRows ), label + "only edited links at risk" );
				check.True( request.LossRows == lostIn + "\n" + lostOut || request.LossRows == lostOut + "\n" + lostIn,
					label + "exact loss endpoints" );
				if ( pass == 0 ) CircuitNativeResetPreview.Cancel( caller );
				check.True( applications == 0 && edited.Active && kept.Active && socket.Plug == plug && plug.Socket == socket &&
					socket.Hold == weld && pairJoint.IsValid() && mount.IsValid() && mount.Body == anchor &&
					root.WorldPosition == pose.Position && root.WorldRotation == pose.Rotation && root.WorldScale == pose.Scale &&
					edited.WireInto( "A" ) == incoming && sink.WireInto( "A" ) == outgoing && edited.WireEnds == ends &&
					kept.WireInto( "D" ) == retainedIn && otherSink.WireInto( "A" ) == retainedOut && kept.WireEnds == retainedEnds &&
					plug.Output( "Connected" ).IsOn && socket.Output( "Connected" ).IsOn &&
					sink.Output( "Out" ).Number == -7 && otherSink.Output( "Out" ).Number == 19,
					label + (pass == 0 ? "cancel preserves live pair" : "fresh preview preserves live pair") );
			}
			request.Confirmed = true;
			var issue = edit( request );
			check.Equal( null, issue, label + "confirm" );
			if ( issue is not null ) return;
			rig.Run( 2, 0.02f );
			CircuitComponent fresh = changePlug ? (CircuitComponent)root.GetComponent<CircuitDataSocket>() :
				(CircuitComponent)root.GetComponent<CircuitDataPlug>();
			if ( !fresh.IsValid() ) { check.True( false, label + "replacement missing" ); return; }
			check.True( fresh.Active && fresh.GameObject == root && fresh.Owner == caller && fresh.CatalogId == request.Entry &&
				(!edited.IsValid() || !edited.Active) && kept.Active && kept.GameObject == (changePlug ? right : left),
				label + "in-place replacement" );
			check.True( !weld.IsValid() || weld.IsDestroyed, label + "pair weld retired" );
			check.True( mount.IsValid() && mount.Active && root.GetComponent<FixedJoint>() == mount && mount.Body == anchor,
				label + "mount survives" );
			check.True( changePlug ? socket.Plug is null && socket.Hold is null : plug.Socket is null, label + "peer released" );
			check.True( fresh.Wires.Count == 0 && string.IsNullOrEmpty( fresh.WireEnds ) &&
				string.IsNullOrEmpty( source.WireEnds ) && sink.WireInto( "A" ) is null && string.IsNullOrEmpty( sink.WireEnds ) &&
				sink.Input( "A" ).Number == 0 && sink.Output( "Out" ).Number == 0, label + "edited links gone" );
			check.True( kept.WireInto( "D" ) == retainedIn && retainedIn.IsLive && retainedIn.Source == other &&
				otherSink.WireInto( "A" ) == retainedOut && retainedOut.IsLive && retainedOut.Source == kept &&
				kept.WireRevision == retainedRevision && otherSink.WireRevision == sinkRevision && kept.WireEnds == retainedEnds &&
				kept.Input( "D" ).Number == -7 && otherSink.Input( "A" ).Number == 0 && otherSink.Output( "Out" ).Number == 0,
				label + "peer links retained and downstream cleared" );
			foreach ( var end in new[] { kept, fresh } )
			{
				check.True( !end.Output( "Connected" ).IsOn, label + "disconnected" );
				foreach ( var slot in CircuitDataPlug.Slots )
					check.Equal( 0.0, end.Output( "Out" + slot ).Number, label + "cleared " + slot );
			}
			other.Value = 31;
			rig.Run( 1, 0.02f );
			check.True( kept.Input( "D" ).Number == 31 && fresh.Input( "D" ).Number == 0 &&
				otherSink.Output( "Out" ).Number == 0, label + "retained input still delivers independently" );
		}
		finally
		{
			CircuitNativeResetPreview.Cancel( caller );
			rig.Dispose();
		}
	}
}
