/// <summary>One click across four devices. Restore the old cable but leave a later edit alone.</summary>
public static class CircuitMultiBatchUndoTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var previousGuard = CircuitBuildGuard.Current();
		try
		{
			CircuitLimits.Links().Clear();
			var caller = Connection.Local;
			var source = rig.Spawn( "comms.plug", Vector3.Left * 128 );
			var prior = (CircuitConstant)rig.Spawn( "input.constant", Vector3.Right * 128 );
			var support = rig.Object( "circuit_test_cable_support", Vector3.Up * 48 );
			Ownable.Set( source.GameObject, caller );
			Ownable.Set( prior.GameObject, caller );
			Ownable.Set( support, caller );
			var targets = new List<CircuitComponent>();
			foreach ( var id in new[] { "gate.negate", "gate.abs", "gate.floor", "gate.ceil" } )
			{
				var target = rig.Spawn( id, Vector3.Forward * (64 + targets.Count * 64) );
				Ownable.Set( target.GameObject, caller );
				targets.Add( target );
			}

			prior.Value = 17;
			prior.RunEvaluate();
			var offset = new Vector3( 3, 5, 7 );
			var route = new CircuitRoute { Paint = 3, Width = 0.6f, Visible = true };
			route.Points.Add( new CircuitBend { Anchor = support, Offset = offset } );
			var occupied = targets[0];
			var seed = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Group = 12770,
				Source = prior, Output = "Out", Target = occupied, Input = "A", WirePaint = 3, Path = route } );
			check.True( seed.Ok && occupied.Input( "A" ).Number == 17, "seed anchored visible cable " + seed.Reason );
			if ( !seed.Ok ) return check.Result();

			var preview = new CircuitBatch { Source = source };
			preview.Preview( occupied, true );
			for ( var i = 1; i < targets.Count; i++ )
				check.True( preview.AddTarget( targets[i] ), "add distinct target " + i );
			var rows = preview.Rows();
			check.True( rows.Count == 4 && preview.AllCurrent() && preview.TotalSelected() == 4, "four selected matches" );
			if ( rows.Count != 4 ) return check.Result();
			var children = new List<CircuitLinkRequest>();
			for ( var i = 0; i < rows.Count; i++ )
			{
				var row = rows[i];
				check.True( row.Target == targets[i] && row.Selected.Count == 1 && row.Selected[0] == "A",
					"one ordered OutA to A match per device " + i );
				children.Add( new CircuitLinkRequest { Target = row.Target, Inputs = row.Selected.ToArray(), Preview = row.Ends } );
			}
			var index = CircuitSystem.State().UndoTokens;
			var before = index.TrackedObjects;
			var original = occupied.WireInto( "A" );
			var veto = new CircuitWireTestVeto { Denied = prior.GameObject };
			CircuitBuildGuard.Install( veto.Allow );
			var single = CircuitHost.Hooks().Link( new CircuitLinkRequest { Caller = caller, Group = 12771,
				Source = source, Output = "OutA", Target = occupied, Input = "A" } );
			check.True( !single.Ok && veto.Hit && occupied.WireInto( "A" ) == original && index.TrackedObjects == before,
				"single replacement checks displaced source before creating undo" );
			veto.Hit = false;
			veto.Denied = support;
			var blocked = CircuitHost.Hooks().Batch( new CircuitLinkRequest { Source = source, Caller = caller,
				Group = 12771, WirePaint = 5, Batches = children.ToArray() } );
			check.True( !blocked.Ok && veto.Hit && occupied.WireInto( "A" ) == original && index.TrackedObjects == before &&
				targets.Skip( 1 ).All( x => x.Wires.Count == 0 ), "denied old anchor leaves entire batch untouched" );
			CircuitBuildGuard.Install( previousGuard );
			var result = CircuitHost.Hooks().Batch( new CircuitLinkRequest { Source = source, Caller = caller,
				Group = 12771, WirePaint = 5, Batches = children.ToArray() } );
			check.True( result.Ok && result.New && result.Object.IsValid() && result.Object != seed.Object &&
				index.TrackedObjects == before + 1, "exactly one fresh batch token " + result.Reason );
			if ( !result.Ok || !result.Object.IsValid() ) return check.Result();
			var token = result.Object.GetComponent<CircuitWireUndoToken>( true );
			check.True( token.IsValid() && token.OwnerId == caller.Id && token.Records.Count == 4 &&
				token.Records.Count( x => x.Previous is not null ) == 1, "four records with one replacement" );
			if ( !token.IsValid() ) return check.Result();
			foreach ( var target in targets )
			{
				var wire = target.WireInto( "A" );
				check.True( target.Wires.Count == 1 && wire?.Source == source && wire.Output == "OutA" &&
					wire.IsLive && wire.Route?.Paint == 5 && !wire.Route.Visible && wire.Route.Points.Count == 0,
					"batch applied hidden blue wire to " + target.CatalogId );
			}

			// A subsequent visibility change keeps the wire identity and both endpoints.
			var edited = targets[1];
			var later = edited.WireInto( "A" );
			check.True( CircuitCableView.SetVisibility( edited, "A", CircuitCableView.Snapshot( edited ), true ),
				"later edit on a different device" );
			var revision = edited.WireRevision;
			support.WorldPosition += Vector3.Up * 24;
			support.WorldRotation = Rotation.FromYaw( 90 );
			var undo = new UndoEvent { Client = caller, Objects = new List<GameObject> { result.Object } };
			check.Equal( 3, index.Undone( undo ), "one undo touches the three unchanged devices" );
			var restored = occupied.WireInto( "A" );
			check.True( restored?.Source == prior && restored.Output == "Out" && restored.IsLive &&
				occupied.Wires.Count == 1 && occupied.Input( "A" ).Number == 17 &&
				Matches( restored.Route, support, offset ), "restore previous signal, paint, width, visibility and live anchor" );
			var view = occupied.GameObject.GetComponent<CircuitCableView>( true );
			check.True( view.IsValid() && view.Paths.Count == 1 && view.Paths[0] == restored,
				"restored visual and signal refer to the same cable" );
			check.True( later is not null && edited.WireInto( "A" ) == later && later.IsLive &&
				later.Source == source && later.Route?.Paint == 5 && later.Route.Visible && edited.WireRevision == revision,
				"later visibility edit survives without rewriting its device" );
			check.True( targets[2].Wires.Count == 0 && targets[3].Wires.Count == 0 && token.Undone &&
				index.TrackedObjects == before, "both new unedited inputs cleared and batch unindexed" );
			var versions = targets.Select( x => x.WireRevision ).ToArray();
			check.Equal( 0, index.Undone( undo ), "second delivery is inert" );
			for ( var i = 0; i < targets.Count; i++ )
				check.Equal( versions[i], targets[i].WireRevision, "no second write on device " + i );
			check.True( occupied.WireInto( "A" ) == restored && edited.WireInto( "A" ) == later,
				"second delivery preserves both remaining wire identities" );

			// Authorize the new group, then revoke the last endpoint before delayed undo.
			var first = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Group = 12772,
				Source = prior, Output = "Out", Target = targets[2], Input = "A" } );
			var last = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Group = 12772,
				Source = prior, Output = "Out", Target = targets[3], Input = "A" } );
			check.True( first.Ok && last.Ok && first.Object == last.Object, "two links share undo" );
			if ( !first.Ok || !last.Ok ) return check.Result();
			veto.Denied = targets[3].GameObject;
			veto.Hit = false;
			CircuitBuildGuard.Install( veto.Allow );
			var revoked = new UndoEvent { Client = caller, Objects = new List<GameObject> { first.Object } };
			check.True( index.Undone( revoked ) == 0 && veto.Hit && targets[2].WireInto( "A" )?.Source == prior &&
				targets[3].WireInto( "A" )?.Source == prior, "revoked last endpoint preserves both wires" );
		}
		finally
		{
			CircuitBuildGuard.Install( previousGuard );
			CircuitLimits.Links().Clear();
			rig.Dispose();
		}
		return check.Result();
	}

	static bool Matches( CircuitRoute route, GameObject support, Vector3 offset )
	{
		if ( route is null || !route.Visible || route.Paint != 3 || route.Width != 0.6f || route.Points.Count != 1 )
			return false;
		var bend = route.Points[0];
		return !bend.Fixed && bend.Anchor == support && bend.Offset == offset &&
			(bend.Resolve( Vector3.Zero ) - support.WorldTransform.PointToWorld( offset )).Length < 0.001f;
	}
}

public sealed class CircuitWireTestVeto
{
	public GameObject Denied { get; set; }
	public bool Hit { get; set; }

	public bool Allow( Connection caller, GameObject target, bool duplicate )
	{
		if ( caller != Connection.Local || duplicate ) return false;
		if ( target != Denied ) return true;
		Hit = true;
		return false;
	}
}
