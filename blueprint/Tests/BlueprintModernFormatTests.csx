using System.Text.Json.Nodes;

/// <summary>Check Blueprint with or without Circuit registered. No direct addon references or user files.</summary>
public static class BlueprintModernFormatTests
{
	const string Current = "{\"__type\":\"CircuitConstant\",\"CatalogId\":\"input.constant\",\"CircuitFormat\":2}";
	const string Unknown = "{\"__type\":\"CircuitRemovedPart\",\"CatalogId\":\"input.constant\",\"CircuitFormat\":2}";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 9 );
		try
		{
			// A normal prop can carry arbitrary user text mentioning an old device.
			var plain = FileData( "{\"__type\":\"ModelRenderer\",\"Note\":\"CircuitRemovedPart\"}" );
			var ordinary = BlueprintClusters.Find( plain.Objects );
			check.True( ordinary.IsComplete && !ordinary.HasCircuit && !ordinary.UnsupportedCircuit, "ordinary content passes" );
			var file = FileData( Current );
			var current = BlueprintClusters.Find( file.Objects );
			check.True( current.HasCircuit && !current.UnsupportedCircuit, "recognize current serialized shape" );
			check.True( ordinary.Available(), "ordinary content needs no Circuit registration" );
			// Use the engine registration, independent of the cluster's availability verdict.
			var registered = Game.TypeLibrary.GetType<Component>( "CircuitConstant" ) is not null;
			check.Equal( registered, current.Available(), "availability follows the required component registration" );
			if ( registered )
			{
				CheckRegistered( check, world, file, null );
				CheckRegistered( check, world, file, current );
			}
			else
			{
				CheckUnavailable( check, world, file, null );
				CheckUnavailable( check, world, file, current );
			}

			Refuse( check, world, FileData( Unknown ), "unknown component with retained ID" );
			Refuse( check, world, FileData( "{\"__type\":\"CircuitConstant\",\"CatalogId\":\"input.constant\"}" ),
				"unversioned part" );
			Refuse( check, world, FileData( "{\"__type\":\"CircuitConstant\",\"CatalogId\":\"input.retired\",\"CircuitFormat\":2}" ),
				"unknown ID" );
			Refuse( check, world, FileData( "{\"__type\":\"CircuitConstant\",\"CatalogId\":\"input.constant\",\"CircuitFormat\":3}" ),
				"unsupported version" );
			Refuse( check, world, FileData( "{\"__type\":\"CircuitConstant\",\"CatalogId\":\"input.constant\",\"CircuitFormat\":2,\"Wires\":[{\"Format\":1},{\"Format\":0}]}" ),
				"legacy wire after valid wire" );
			Refuse( check, world, FileData( Current + ",{\"__type\":\"CircuitCableView\",\"Paths\":[{\"Format\":1,\"Link\":{}}]}" ),
				"legacy path link on a current receiver" );
			Refuse( check, world, FileData( "{\"__type\":\"CircuitCableView\",\"Paths\":[]}" ), "orphan view" );
			CheckBudget( check, world, plain, ordinary );
			CheckCap( check, world );
		}
		finally { world.Clean(); }
		return check.Result();
	}

	// Two plain roots before the incompatible final child. Only the last root costs two objects.
	static BlueprintData FileData( string parts )
	{
		var text = "{\"Objects\":[{\"Name\":\"First\"},{\"Name\":\"Second\"},{\"Name\":\"Last\",\"Children\":[{\"Components\":[" +
			parts + "]}]}]}";
		return BlueprintData.Read( text );
	}

	static void Refuse( BlueprintCheck check, BlueprintTestWorld world, BlueprintData data, string reason )
	{
		var original = data.Objects.ToJsonString();
		var job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true );
		var refusal = job.Prepare();
		world.Track( job.Roots );
		check.Equal( "blueprint.refuse.circuit_format", refusal, reason );
		check.True( job.IsDone && job.IsCancelled && !job.IsPrepared && job.ReadObjects == 0 && job.Spawned == 0 &&
			job.Roots.Count == 0 && data.Objects.ToJsonString() == original, reason + " refused before mutation" );
	}

	static void CheckRegistered( BlueprintCheck check, BlueprintTestWorld world, BlueprintData data, BlueprintClusters cache )
	{
		var original = data.Objects.ToJsonString();
		var job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
		{ Clusters = cache };
		try
		{
			var refusal = job.Prepare();
			check.Equal( null, refusal, "known format with the addon" );
			check.True( job.IsPrepared && !job.IsCancelled && job.ReadObjects == 4 && job.Roots.Count == 3 &&
				job.Spawned == 0 && (cache is null || job.Clusters == cache), "prepare all four objects without spawning" );
			check.Equal( original, data.Objects.ToJsonString(), "preparation leaves saved content untouched" );
			if ( job.Roots.Count != 3 ) return;
			var last = job.Roots[2].Serialize();
			var retained = 0;
			if ( last is not null && last["Children"] is JsonArray children && children.Count == 1 &&
				children[0] is JsonObject child && child["Components"] is JsonArray parts )
			{
				foreach ( var part in parts )
					if ( part?["__type"]?.ToString() == "CircuitConstant" ) retained++;
			}
			check.Equal( 1, retained, "the final child retained its registered component exactly once" );
		}
		finally
		{
			world.Track( job.Roots );
			if ( !job.IsDone ) job.Discard();
		}
	}

	static void CheckUnavailable( BlueprintCheck check, BlueprintTestWorld world, BlueprintData data, BlueprintClusters cache )
	{
		var job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
		{ Clusters = cache };
		var refusal = job.Prepare();
		world.Track( job.Roots );
		check.Equal( "blueprint.refuse.circuit_unavailable", refusal, "known format without the addon" );
		check.True( job.IsCancelled && job.ReadObjects == 0 && job.Spawned == 0 && job.Roots.Count == 0 &&
			(cache is null || job.Clusters == cache), "cold and cached checks refuse before deserialization" );
	}

	static void CheckCap( BlueprintCheck check, BlueprintTestWorld world )
	{
		var policy = BlueprintPolicy.Current();
		var prior = policy.MaxGroupObjects;
		try
		{
			var data = FileData( Unknown );
			var clip = new BlueprintClip( data );
			policy.MaxGroupObjects = 1;
			var first = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
			{ Clusters = clip.Clusters };
			check.Equal( "blueprint.refuse.group_too_big", first.Prepare(), "two-object root exceeds one-object cap" );
			world.Track( first.Roots );
			check.True( first.Clusters.TooBig && first.Clusters == clip.Clusters && first.ReadObjects == 0,
				"unchanged cap keeps early refusal" );
			policy.MaxGroupObjects = 2;
			var second = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
			{ Clusters = clip.Clusters };
			check.True( second.Clusters != first.Clusters, "raising cap invalidates the incomplete graph" );
			check.Equal( "blueprint.refuse.circuit_format", second.Prepare(), "fresh walk reaches incompatible child" );
			world.Track( second.Roots );
			check.True( second.Clusters == clip.Clusters && second.Clusters.UnsupportedCircuit && second.ReadObjects == 0 &&
				second.Roots.Count == 0, "held clip reuses checked replacement without a scene read" );
			policy.MaxGroupObjects = 0;
			check.True( !first.Clusters.Matches( data.Objects ) && second.Clusters == clip.Clusters,
				"unlimited policy also invalidates only the truncated walk" );
		}
		finally { policy.MaxGroupObjects = prior; }
	}

	static void CheckBudget( BlueprintCheck check, BlueprintTestWorld world, BlueprintData plain, BlueprintClusters ordinary )
	{
		var policy = BlueprintPolicy.Current();
		var limit = policy.PrepareObjectsPerTick;
		try
		{
			policy.PrepareObjectsPerTick = 2;
			var driver = BlueprintPasteDriver.For( Game.ActiveScene );
			var data = FileData( Unknown );
			var partial = new BlueprintClusters();
			check.True( !partial.Step( plain.Objects, null, 1 ) && partial.Walked == 1, "partial graph for another clip" );
			foreach ( var stale in new[] { ordinary, partial } )
			{
				driver.NewTick();
				var job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
				{ Clusters = stale };
				var first = job.PrepareStep( driver );
				check.True( first is null && !job.IsDone && job.Clusters != stale && job.Clusters.Matches( data.Objects ) &&
					job.Clusters.Walked == 2 && !job.Clusters.IsComplete && driver.PreparedThisTick == 2 &&
					job.ReadObjects == 0 && job.Roots.Count == 0, "replace stale graph and spend the first two objects only" );
				var waiting = job.PrepareStep( driver );
				check.True( waiting is null && job.Clusters.Walked == 2 && driver.PreparedThisTick == 2 &&
					job.ReadObjects == 0, "no second reservation on exhausted tick" );

				driver.NewTick();
				var rejected = job.PrepareStep( driver );
				world.Track( job.Roots );
				check.Equal( "blueprint.refuse.circuit_format", rejected, "late child refuses entire file" );
				check.True( driver.PreparedThisTick == 2 && job.Clusters.UnsupportedCircuit && job.Clusters.IsComplete &&
					job.ReadObjects == 0 && job.Roots.Count == 0, "charge parent and child without deserializing" );

				driver.NewTick();
				var repeat = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
				{ Clusters = job.Clusters };
				var cached = repeat.PrepareStep( driver );
				world.Track( repeat.Roots );
				check.Equal( "blueprint.refuse.circuit_format", cached, "cached incompatibility remains a refusal" );
				check.True( repeat.Clusters == job.Clusters && driver.PreparedThisTick == 0 && repeat.ReadObjects == 0 &&
					repeat.Roots.Count == 0, "same immutable source reuses refusal without a second walk" );
			}
		}
		finally { policy.PrepareObjectsPerTick = limit; }
	}
}
