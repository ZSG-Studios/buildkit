using System.Text.Json.Nodes;

/// <summary>Exercise the stored JSON, including refusal after a graph was cached.</summary>
public static class ModernPasteTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var source = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( -96, 0, 0 ), "modern_sender" );
			var target = rig.Circuit( "gate.greater", new Vector3( 96, 0, 0 ), "modern_receiver" );
			var anchor = rig.Prop( new Vector3( 0, 96, 0 ), "modern_anchor" );
			var outside = rig.Prop( new Vector3( 0, -256, 0 ), "modern_omitted" );
			anchor.WorldRotation = Rotation.FromYaw( 30 );
			var offset = new Vector3( 5, 7, 11 );
			var fixedPoint = rig.Base + new Vector3( 32, 48, 16 );
			source.Value = 7;
			var path = new CircuitRoute { Paint = 4, Width = 0.4f, Visible = true };
			path.Points.Add( new CircuitBend { Anchor = anchor, Offset = offset } );
			path.Points.Add( new CircuitBend { Anchor = outside, Offset = Vector3.Up } );
			path.Points.Add( new CircuitBend { Fixed = true, Offset = fixedPoint } );
			var link = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = rig.Caller, Source = source, Output = "Out", Target = target, Input = "A", WirePaint = 4, Path = path
			} );
			check.True( link.Ok, "modern connection " + link.Reason );
			if ( !link.Ok ) return check.Result();
			CircuitSystem.Step( 0 );
			var text = rig.CopyArea( Vector3.Zero, 320, false );
			check.True( text is not null && rig.LastCount == 3, "copy supported assembly " + rig.LastReason );
			if ( text is null || rig.LastCount != 3 ) return check.Result();
			var good = BlueprintData.Read( text );
			var graph = BlueprintClusters.Find( good.Objects );
			check.True( graph.HasCircuit && !graph.UnsupportedCircuit, "new format survives serialization" );
			WireFormat( check, rig, text, "Wires" );
			WireFormat( check, rig, text, "Paths" );
			var tree = JsonNode.Parse( text ).AsObject();
			var objects = tree["Objects"].AsArray();
			JsonObject saved = null;
			foreach ( var root in objects )
			{
				if ( root["Components"] is not JsonArray parts ) continue;
				foreach ( var part in parts )
					if ( part["CatalogId"]?.ToString() == "input.constant" ) saved = part.AsObject();
			}
			check.True( saved is not null && saved["CircuitFormat"]?.ToString() == "2", "explicit version in saved data" );
			if ( saved is null ) return check.Result();
			// Last child of the last root. A per-group check could already have read the other props.
			var old = saved.DeepClone().AsObject();
			old.Remove( "CircuitFormat" );
			old["__guid"] = Guid.NewGuid().ToString();
			var components = new JsonArray();
			components.Add( old );
			var child = new JsonObject { ["__guid"] = Guid.NewGuid().ToString(), ["Components"] = components };
			var last = objects[objects.Count - 1].AsObject();
			if ( last["Children"] is not JsonArray ) last["Children"] = new JsonArray();
			last["Children"].AsArray().Add( child );
			var mixed = BlueprintData.Read( tree.ToJsonString() );
			var cached = new BlueprintClusters();
			Reject( check, rig, mixed, cached, "cold mixed file" );
			check.True( cached.IsComplete && cached.UnsupportedCircuit, "cached refusal" );
			Reject( check, rig, mixed, cached, "repeat mixed file" );
			Reject( check, rig, mixed, graph, "unrelated valid cache" );
			old["CircuitFormat"] = 1;
			Reject( check, rig, BlueprintData.Read( tree.ToJsonString() ), null, "earlier format" );
			old["CircuitFormat"] = 2;
			old["CatalogId"] = "gate.greater";
			Reject( check, rig, BlueprintData.Read( tree.ToJsonString() ), null, "valid id on wrong component type" );
			old["CatalogId"] = "retired.input";
			Reject( check, rig, BlueprintData.Read( tree.ToJsonString() ), null, "unknown id with new marker" );
			check.True( source.IsValid() && target.IsValid() && anchor.IsValid() && target.WireInto( "A" )?.Source == source,
				"refusal leaves the source assembly intact" );

			var upload = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			check.Equal( null, upload, "reload saved assembly" );
			if ( upload is not null ) return check.Result();
			GameObject token = null;
			var point = rig.Base + new Vector3( 0, 0, 500 );
			var request = new BlueprintPasteRequest
			{
				Caller = rig.Caller, Player = rig.Player, Point = point, Yaw = 90f,
				OnUndo = ( GameObject go ) => { token = go; return true; }
			};
			var result = BlueprintHost.Hooks().Paste( request );
			check.True( !result.Refused, "admit rotated paste " + result.Reason );
			if ( result.Refused ) return check.Result();
			var job = BlueprintCallers.For( rig.Caller )?.Job;
			check.True( job is not null, "host queued paste" );
			if ( job is null ) return check.Result();
			job.RunToEnd();
			var roots = job.Roots.ToList();
			rig.Track( roots );
			if ( token.IsValid() ) rig.Track( new[] { token } );
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			var sender = BuildkitRig.CircuitOn( roots, "modern_sender" ) as CircuitConstant;
			var receiver = BuildkitRig.CircuitOn( roots, "modern_receiver" );
			check.True( roots.Count == 3 && sender.IsValid() && receiver.IsValid() && sender != source &&
				receiver != target && sender.Value == 7 && receiver.WireInto( "A" )?.Source == sender,
				"supported save restores independent parts and wiring " + job.Refusal );
			var support = BuildkitRig.Named( roots, "modern_anchor" );
			check.True( support.IsValid() && support != anchor && good.Origin is not null, "copied supporting prop and origin" );
			if ( !support.IsValid() || !receiver.IsValid() || !sender.IsValid() || good.Origin is null ) return check.Result();
			var pose = BlueprintPlacement.OnSurface( point, 90f, good.Bounds );
			var fixedExpected = pose.PointToWorld( good.Origin.Value.PointToLocal( fixedPoint ) );
			var expected = pose.PointToWorld( good.Origin.Value.PointToLocal( anchor.WorldTransform.PointToWorld( offset ) ) );
			var copy = receiver.WireInto( "A" )?.Route;
			check.True( Matches( copy, support, expected, fixedExpected ), "rotated paste remaps included bend and skips excluded one" );
			var view = receiver.GameObject.GetComponent<CircuitCableView>();
			check.True( view.IsValid() && view.Paths.Count == 1 && view.Paths[0].Source == sender &&
				Matches( view.Paths[0].Route, support, expected, fixedExpected ), "displayed cable matches saved signal wire" );
			support.WorldPosition += Vector3.Up * 35f;
			support.WorldRotation = Rotation.FromYaw( 180 );
			check.True( Matches( copy, support, support.WorldTransform.PointToWorld( offset ), fixedExpected ),
				"pasted bend follows movement and rotation" );
			support.DestroyImmediate();
			var previous = sender.WorldPosition;
			check.True( copy is not null && copy.Points.Count == 2 && copy.Points[0].Resolve( previous ) == previous,
				"lost support bypasses only its own bend" );
			sender.Value = 12;
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.True( receiver.Input( "A" ).Number == 12 && source.Value == 7 && path.Points.Count == 3 &&
				path.Points[0].Anchor == anchor && path.Points[1].Anchor == outside, "signal survives, originals unchanged" );
			check.True( token.IsValid() && BlueprintUndoBundle.Find( token ).IsValid(), "one scoped paste bundle" );
			if ( token.IsValid() )
			{
				check.Equal( 1, BlueprintUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { token } } ), "targeted undo" );
				check.True( BuildkitRig.AllGone( roots ) && source.IsValid() && target.IsValid() && anchor.IsValid() &&
					outside.IsValid(), "only pasted members removed" );
			}
		}
		finally
		{
			rig.Clean();
		}
		return check.Result();
	}

	static bool Matches( CircuitRoute route, GameObject anchor, Vector3 expected, Vector3 fixedExpected )
	{
		return route is not null && route.Paint == 4 && route.Visible && MathF.Abs( route.Width - 0.4f ) < 0.001f &&
			route.Points?.Count == 2 && route.Points[0].Anchor == anchor && !route.Points[0].Fixed &&
			(route.Points[0].Resolve( Vector3.Zero ) - expected).Length < 0.05f && route.Points[1].Fixed &&
			(route.Points[1].Offset - fixedExpected).Length < 0.05f;
	}

	static void WireFormat( BuildkitCheck check, BuildkitRig rig, string text, string key )
	{
		var tree = JsonNode.Parse( text ).AsObject();
		JsonArray list = null;
		foreach ( var root in tree["Objects"].AsArray() )
		{
			if ( root["Components"] is not JsonArray components ) continue;
			foreach ( var part in components )
				if ( part[key] is JsonArray items && items.Count > 0 ) list = items;
		}
		check.True( list is not null, key + " serialized" );
		if ( list is null ) return;
		var first = list[0].AsObject();
		check.True( first["Format"]?.ToString() == "1" && first["Link"] is null, key + " current defaults" );
		first.Remove( "Link" );
		var valid = BlueprintClusters.Find( tree["Objects"].AsArray() );
		check.True( valid.HasCircuit && !valid.UnsupportedCircuit, key + " permits omitted Link" );
		first["Link"] = null;
		var extra = first.DeepClone().AsObject();
		list.Add( extra );
		extra.Remove( "Format" );
		Reject( check, rig, BlueprintData.Read( tree.ToJsonString() ), null, key + " missing wire version" );
		extra["Format"] = 0;
		Reject( check, rig, BlueprintData.Read( tree.ToJsonString() ), null, key + " legacy wire after valid wire" );
		extra["Format"] = 2;
		Reject( check, rig, BlueprintData.Read( tree.ToJsonString() ), null, key + " unsupported wire version" );
		extra["Format"] = 1;
		extra["Link"] = new JsonObject { ["_type"] = "gameobject", ["go"] = Guid.NewGuid().ToString() };
		var mixed = BlueprintData.Read( tree.ToJsonString() );
		var graph = BlueprintClusters.Find( mixed.Objects );
		Reject( check, rig, mixed, graph, key + " cached link with current wire version" );
	}

	static void Reject( BuildkitCheck check, BuildkitRig rig, BlueprintData data, BlueprintClusters graph, string label )
	{
		var before = data.Objects.ToJsonString();
		var job = new BlueprintPasteJob( Game.ActiveScene, rig.Caller, data, new Transform( rig.Base ), true, true )
		{ Clusters = graph };
		var reason = job.Prepare();
		rig.Track( job.Roots );
		check.Equal( "blueprint.refuse.circuit_format", reason, label );
		check.True( job.IsDone && job.IsCancelled && !job.IsPrepared && job.ReadObjects == 0 &&
			job.Roots.Count == 0 && job.Spawned == 0 && before == data.Objects.ToJsonString(), label + " before any read or mutation" );
	}
}
