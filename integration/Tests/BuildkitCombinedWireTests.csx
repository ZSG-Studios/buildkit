using System.Text.Json.Nodes;

/// <summary>One promoted input, two independent sources and a plain fan-out sibling.</summary>
public static class BuildkitCombinedWireTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var left = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( -96, 0, 0 ), "combined_left" );
			var right = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( 96, 0, 0 ), "combined_right" );
			var gate = rig.Circuit( "gate.add", Vector3.Zero, "combined_gate" );
			left.Value = 7;
			right.Value = 11;
			check.Equal( null, rig.Wire( left, "Out", gate, "A" ), "initial single" );
			var link = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = rig.Caller, Source = right, Output = "Out", Target = gate, Input = "A", Combine = CircuitCombine.Sum
			} );
			check.True( link.Ok, "promote A to Sum " + link.Reason );
			if ( !link.Ok ) return check.Result();
			check.Equal( null, rig.Wire( left, "Out", gate, "B" ), "same source may also feed B" );
			CircuitSystem.Step( 0 );
			check.True( Matches( gate, left, right, 25 ), "original receives (7 + 11) + 7" );
			var text = rig.Copy( gate.GameObject );
			check.True( text is not null && rig.LastCount == 3, "connected copy " + rig.LastReason );
			if ( text is null || rig.LastCount != 3 ) return check.Result();
			Malformed( check, rig, text );

			var refusal = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			check.Equal( null, refusal, "reload original saved bytes" );
			if ( refusal is not null ) return check.Result();
			var roots = rig.Paste( Vector3.Up * 500 );
			var a = BuildkitRig.CircuitOn( roots, "combined_left" ) as CircuitConstant;
			var b = BuildkitRig.CircuitOn( roots, "combined_right" ) as CircuitConstant;
			var copy = BuildkitRig.CircuitOn( roots, "combined_gate" );
			CircuitSystem.Step( 0 );
			var ok = roots.Count == 3 && a.IsValid() && b.IsValid() && copy.IsValid() &&
				a != left && b != right && copy != gate && Matches( copy, a, b, 25 );
			check.True( ok, "remapped both Sum contributors and plain B " + rig.LastReason );
			if ( !ok ) return check.Result();
			a.Value = 3;
			CircuitSystem.Step( 0 );
			check.True( Matches( copy, a, b, 17 ), "copied first source updates both inputs" );
			b.Value = 5;
			CircuitSystem.Step( 0 );
			check.True( Matches( copy, a, b, 11 ), "copied second source updates only A" );
			check.True( Matches( gate, left, right, 25 ), "original delivery independent" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static bool Matches( CircuitComponent gate, CircuitConstant left, CircuitConstant right, double expected )
	{
		return gate.Wires.Count == 3 && BuildkitRig.Number( gate ) == expected &&
			Has( gate, "A", left, CircuitCombine.Sum ) && Has( gate, "A", right, CircuitCombine.Sum ) &&
			Has( gate, "B", left, CircuitCombine.Single );
	}

	static bool Has( CircuitComponent gate, string input, CircuitConstant source, int mode ) =>
		gate.Wires.Any( w => w.IsLive && w.Source == source && w.Output == "Out" && w.Input == input && w.Combine == mode );

	static void Malformed( BuildkitCheck check, BuildkitRig rig, string text )
	{
		var tree = JsonNode.Parse( text ).AsObject();
		JsonArray wires = null;
		foreach ( var root in tree["Objects"].AsArray() )
		{
			if ( root["Components"] is not JsonArray parts ) continue;
			foreach ( var part in parts )
				if ( part["CatalogId"]?.ToString() == "gate.add" ) wires = part["Wires"] as JsonArray;
		}
		check.True( wires?.Count == 3, "three serialized rows" );
		if ( wires?.Count != 3 ) return;
		var pair = wires.Where( w => w["Input"]?.ToString() == "A" ).ToList();
		check.True( pair.Count == 2, "two serialized A contributors" );
		if ( pair.Count != 2 ) return;
		var first = pair[0].AsObject();
		var last = pair[1].AsObject();
		first["Combine"] = CircuitCombine.Last + 1;
		Reject( check, rig, tree, "unknown mode" );
		first["Combine"] = "3";
		Reject( check, rig, tree, "non-integer mode" );
		first["Combine"] = CircuitCombine.Min;
		Reject( check, rig, tree, "mixed modes" );
		first.Remove( "Combine" );
		last.Remove( "Combine" );
		Reject( check, rig, tree, "multiple implicit singles" );
		first["Combine"] = CircuitCombine.Sum;
		last["Combine"] = CircuitCombine.Sum;
		last["Source"] = first["Source"].DeepClone();
		Reject( check, rig, tree, "duplicate exact connection" );
	}

	static void Reject( BuildkitCheck check, BuildkitRig rig, JsonObject tree, string label )
	{
		var data = BlueprintData.Read( tree.ToJsonString() );
		var job = new BlueprintPasteJob( Game.ActiveScene, rig.Caller, data, new Transform( rig.Base ), true, true )
			{ Clusters = BlueprintClusters.Find( data.Objects ) };
		var reason = job.Prepare();
		rig.Track( job.Roots );
		check.Equal( BlueprintCircuitFormat.Refusal, reason, label );
		check.True( job.IsCancelled && job.ReadObjects == 0 && job.Roots.Count == 0 && job.Spawned == 0, label + " before scene reads" );
	}
}
