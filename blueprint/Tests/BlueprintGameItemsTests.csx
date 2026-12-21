/// <summary>Game exclusions must cover the whole payload, including deferred work and cached walks.</summary>
public static class BlueprintGameItemsTests
{
	const string Denied = "blueprint.refuse.not_allowed";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 9 );
		try
		{
			var prop = world.Prop( Vector3.Zero );
			check.Equal( null, world.Copy( prop ), "ordinary copy admitted" );
			var session = BlueprintCallers.For( world.Caller );
			var original = session.Clip;
			check.True( original is not null, "ordinary copy published" );
			if ( original is null ) return check.Result();

			var text = "{\"Objects\":[{\"Name\":\"first\"},{\"Name\":\"last\",\"Children\":[{\"Components\":[{\"__type\":\"CircuitMeterScreen\",\"CircuitFormat\":2,\"CatalogId\":\"display.graph\"}]}]}]}";
			var data = BlueprintData.Read( text );
			var cached = BlueprintClusters.Find( data.Objects );
			check.True( cached.HasCircuit && !cached.UnsupportedCircuit, "graph was allowed before the restriction" );
			var download = new BlueprintDownload();
			download.Start( text, 16, ( BlueprintChunk chunk ) => true );
			check.Equal( 16, download.SendNext(), "first chunk sent before restriction" );
			var restore = BlueprintGameItems.Restrict( new[] { "display.graph" } );
			try
			{
				var gauge = BlueprintData.Read( text.Replace( "display.graph", "display.gauge" ) );
				check.True( BlueprintCircuitFormat.Allowed( gauge.Objects ), "shared renderer does not exclude a sibling catalog id" );
				check.Equal( Denied, world.Upload( text, BlueprintPolicy.Current().ChunkChars ), "saved nested part refused before publication" );
				check.True( session.Clip == original, "failed upload leaves previous clip intact" );
				check.True( download.SendNext() == 0 && !download.IsActive, "revoked download stops before next chunk" );
				var held = new BlueprintClip( data );
				session.Clip = held;
				check.Equal( Denied, world.Paste( Vector3.Up * 200 ), "existing clipboard refused at admission" );
				check.True( session.Job is null && session.Clip == held, "no job or clipboard replacement" );
				session.Clip = original;
				var job = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, new Transform( world.Base ), true, true )
					{ Clusters = cached };
				check.Equal( Denied, job.Prepare(), "cached direct paste refused" );
				world.Track( job.Roots );
				check.True( job.IsCancelled && job.ReadObjects == 0 && job.Roots.Count == 0, "no partial scene read" );
			}
			finally { restore(); }

			check.True( BlueprintCircuitFormat.Allowed( data.Objects ), "scope released" );
			var hooks = BlueprintHost.Hooks();
			var result = hooks.Copy( new BlueprintSelection { Caller = world.Caller, Target = prop, Point = prop.WorldPosition } );
			var copy = session.CopyJob;
			check.True( !result.Refused && copy is not null, "deferred copy admitted" );
			var paste = new BlueprintPasteJob( Game.ActiveScene, world.Caller, original.Data, new Transform( world.Base + Vector3.Up * 200 ), true, true );
			check.Equal( null, paste.Prepare(), "prepared before tool veto" );
			world.Track( paste.Roots );
			restore = BlueprintGameItems.Restrict( new[] { "blueprint" } );
			try
			{
				BlueprintPasteDriver.For( Game.ActiveScene ).StepCopies( false );
				check.True( copy is not null && copy.Refusal == Denied && session.Clip == original, "queued copy cannot publish" );
				check.Equal( Denied, world.Copy( prop ), "connected selection" );
				check.Equal( Denied, world.CopyArea( Vector3.Zero, 128, false ), "area selection" );
				check.Equal( Denied, world.Paste( null, original: true ), "original placement" );
				check.Equal( Denied, world.Upload( text, 16 ), "upload admission" );
				paste.Step( 1 );
				check.True( paste.IsCancelled && paste.Refusal == Denied && paste.Spawned == 0, "prepared roots cannot spawn" );
				check.True( paste.Roots.All( x => !x.IsValid() || x.IsDestroyed || !x.Enabled ), "rollback is inert" );
			}
			finally { restore(); }
			check.True( BlueprintGameItems.Allows( "blueprint" ) && session.Clip == original, "scope restores tool and retains clip" );
		}
		finally { world.Clean(); }
		return check.Result();
	}
}
