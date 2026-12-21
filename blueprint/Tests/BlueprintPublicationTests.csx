using System.Text.Json.Nodes;

/// <summary>Publication must finish once, against the current session and policy.</summary>
public static class BlueprintPublicationTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -9 );
		var otherId = Guid.NewGuid();
		try
		{
			var policy = BlueprintPolicy.Current();
			policy.CopySliceRoots = 1;
			var mine = BlueprintCallers.For( world.Caller );
			var roots = new List<GameObject>();
			for ( var i = 0; i < 3; i++ )
			{
				var go = world.Prop( Vector3.Forward * (64f * i), "publication_" + i );
				go.GetComponent<Rigidbody>().MotionEnabled = false;
				roots.Add( go );
			}
			var origin = new Transform( roots[0].WorldPosition );
			var whole = DuplicationData.CreateFromObjects( roots, origin );
			if ( whole.PreviewModels is null || whole.PreviewModels.Count == 0 ) return "missing publication preview fixture";
			// Independent reference for the original client format, including field order.
			var packages = new JsonArray();
			if ( whole.Packages is not null )
				foreach ( var package in whole.Packages ) packages.Add( JsonValue.Create( package ) );
			var expected = new JsonObject();
			expected["Objects"] = whole.Objects;
			expected["Bounds"] = Json.ToNode( whole.Bounds );
			expected["PreviewModels"] = Json.ToNode( whole.PreviewModels );
			expected["Packages"] = packages;
			expected[BlueprintData.OriginKey] = Json.ToNode( origin );
			var text = expected.ToJsonString();

			var chunks = new List<string>();
			var first = Begin( mine, roots, origin, chunks );
			var steps = 0;
			while ( !first.IsDone && steps < 256 )
			{
				steps++;
				first.Step( 1 );
				if ( !first.IsDone ) Quiet( check, mine, null, chunks, "initial" );
			}
			if ( !first.IsDone || first.Refusal is not null || mine.Clip is null )
				return "initial publication failed " + first.Refusal;
			check.True( steps > roots.Count && first.Slices == roots.Count && mine.CopyJob is null, "sliced publication completed and released" );
			var prior = mine.Clip;
			check.True( prior.Data.Text == text && prior.HasShape, "original text including previews and cached shape" );
			Drain( check, mine, chunks, text );
			first.Step( 1 );
			Quiet( check, mine, prior, chunks, "completed job cannot republish" );

			var priorGuard = BlueprintBuildGuard.Current();
			try
			{
				GameObject revokedSource = null;
				BlueprintBuildGuard.Install( ( Connection caller, GameObject target, bool duplicate ) =>
					caller == world.Caller && duplicate && target != revokedSource );
				var revoked = Stage( check, mine, roots, origin, chunks );
				revokedSource = roots[1];
				Refused( check, revoked, mine, prior, chunks, "blueprint.refuse.not_yours" );
			}
			finally { BlueprintBuildGuard.Install( priorGuard ); }

			// Interrupt the final turn after formatting and validation have both completed.
			var stopped = Stage( check, mine, roots, origin, chunks );
			stopped.Stop();
			stopped.Step( 1 );
			check.True( stopped.IsDone && stopped.Refusal is null && mine.CopyJob is null, "Stop releases only its job" );
			Quiet( check, mine, prior, chunks, "Stop" );

			var cleared = Stage( check, mine, roots, origin, chunks );
			check.True( BlueprintServerHost.Clear( world.Caller ).Done, "clear accepted" );
			check.True( cleared.IsDone && mine.CopyJob is null, "clear stops the active copy" );
			var fresh = Begin( mine, roots, origin, chunks );
			cleared.Step( 1 );
			check.True( mine.CopyJob == fresh && !fresh.IsDone, "obsolete step cannot release successor" );
			Quiet( check, mine, null, chunks, "clear" );
			fresh.Stop();

			mine.Clip = prior;
			var replaced = Stage( check, mine, roots, origin, chunks );
			var successor = Begin( mine, roots, origin, chunks );
			replaced.Step( 1 );
			check.True( replaced.IsDone && replaced.Refusal is null && mine.CopyJob == successor, "replacement retains the slot" );
			Quiet( check, mine, prior, chunks, "replacement" );
			successor.Stop();

			var superseded = Stage( check, mine, roots, origin, chunks );
			var uploaded = new BlueprintClip( BlueprintData.Read( text ) );
			mine.Clip = uploaded;
			superseded.Step( 1 );
			check.True( superseded.IsDone && mine.CopyJob is null, "newer upload supersedes pending copy" );
			Quiet( check, mine, uploaded, chunks, "upload" );
			mine.Clip = prior;

			var denied = Stage( check, mine, roots, origin, chunks );
			policy.Allow = ( Connection c ) => "blueprint.refuse.not_allowed";
			Refused( check, denied, mine, prior, chunks, "blueprint.refuse.not_allowed" );
			policy.Allow = null;

			var limited = Stage( check, mine, roots, origin, chunks );
			var max = policy.MaxChars;
			policy.MaxChars = text.Length - 1;
			Refused( check, limited, mine, prior, chunks, "blueprint.refuse.too_big" );
			policy.MaxChars = max;

			var content = Stage( check, mine, roots, origin, chunks );
			var cap = policy.MaxObjects;
			policy.MaxObjects = roots.Count - 1;
			Refused( check, content, mine, prior, chunks, "blueprint.refuse.too_many" );
			policy.MaxObjects = cap;

			var competing = Stage( check, mine, roots, origin, chunks );
			var room = (int)BlueprintCallers.HeldChars( mine ) + text.Length;
			policy.MaxHeldCharsTotal = room;
			var other = new BlueprintCaller { Clip = new BlueprintClip( BlueprintData.Read( text ) ) };
			BlueprintCallers.Adopt( otherId, other );
			Refused( check, competing, mine, prior, chunks, "blueprint.refuse.server_busy" );
			check.True( other.Clip.Data.Text == text, "other caller retains its copy" );

			policy.MaxHeldCharsTotal = room + text.Length;
			var reserved = Stage( check, mine, roots, origin, chunks );
			check.True( mine.Upload.Begin( 1, 1, max, policy.ChunkChars ) is null, "one-character upload reservation" );
			Refused( check, reserved, mine, prior, chunks, "blueprint.refuse.server_busy" );
			check.Equal( 1, mine.Upload.ReservedChars, "refusal preserves the incoming upload" );
			mine.Upload.Reset();

			var exact = Stage( check, mine, roots, origin, chunks );
			exact.Step( 1 );
			check.True( exact.IsDone && exact.Refusal is null && mine.CopyJob is null &&
				mine.Clip != prior && mine.Clip?.Data.Text == text, "old clip replaced at exact global cap" );
			Drain( check, mine, chunks, text );
		}
		finally
		{
			BlueprintCallers.Release( otherId );
			world.Clean();
		}
		return check.Result();
	}

	static BlueprintCopyJob Begin( BlueprintCaller session, List<GameObject> roots, Transform origin, List<string> chunks )
	{
		var job = new BlueprintCopyJob( Game.ActiveScene, session, Connection.Local, roots, origin,
			( BlueprintChunk chunk ) => { chunks.Add( chunk.Text ); return true; } );
		session.CopyJob = job;
		return job;
	}

	static BlueprintCopyJob Stage( BlueprintCheck check, BlueprintCaller session, List<GameObject> roots,
		Transform origin, List<string> chunks )
	{
		var prior = session.Clip;
		var job = Begin( session, roots, origin, chunks );
		for ( var i = 0; i < 256 && !job.IsDone && job.Phase != "publish"; i++ ) job.Step( 1 );
		check.True( job.Done == job.Total && job.Phase == "publish" && session.CopyJob == job, "pending publication after serialization" );
		Quiet( check, session, prior, chunks, "staging" );
		return job;
	}

	static void Quiet( BlueprintCheck check, BlueprintCaller session, BlueprintClip prior, List<string> chunks, string label )
	{
		check.True( session.Clip == prior && !session.Download.IsActive && chunks.Count == 0, label + " leaves clip and download untouched" );
	}

	static void Refused( BlueprintCheck check, BlueprintCopyJob job, BlueprintCaller session, BlueprintClip prior,
		List<string> chunks, string reason )
	{
		job.Step( 1 );
		check.True( job.IsDone && session.CopyJob is null && job.Refusal == reason, "late refusal " + reason );
		job.Step( 1 );
		Quiet( check, session, prior, chunks, reason );
	}

	static void Drain( BlueprintCheck check, BlueprintCaller session, List<string> chunks, string text )
	{
		var download = session.Download;
		while ( download.IsActive && download.SendNext() > 0 ) { }
		check.True( !download.IsActive && string.Concat( chunks.ToArray() ) == text, "exact download including preview models" );
		chunks.Clear();
	}
}
