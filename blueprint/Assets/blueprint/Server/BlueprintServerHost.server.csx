//
// Host only: this file runs on the host and is never sent to clients.
// Every Blueprint rule and action is decided here. Startup code below plugs it into BlueprintHost.
//

BlueprintHost.Hooks().Host = new BlueprintHostCallbacks();

public sealed class BlueprintHostCallbacks : BlueprintHostApi
{
	public override BlueprintResult Copy( BlueprintSelection request ) => BlueprintServerHost.Copy( request );
	public override BlueprintResult UploadBegin( Connection caller, int length, int count ) => BlueprintServerHost.UploadBegin( caller, length, count );
	public override BlueprintResult UploadChunk( Connection caller, int index, string chunk ) => BlueprintServerHost.UploadChunk( caller, index, chunk );
	public override BlueprintResult Paste( BlueprintPasteRequest request ) => BlueprintServerHost.Paste( request );
	public override BlueprintResult Progress( Connection caller ) => BlueprintServerHost.Progress( caller );
	public override BlueprintResult Clear( Connection caller ) => BlueprintServerHost.Clear( caller );
}

/// <summary>
/// The host side of Blueprint: copy, transfer and paste, each checked against <see cref="BlueprintPolicy"/>.
/// </summary>
public static class BlueprintServerHost
{
	/// <summary>
	/// Copies the request's selection into the caller's blueprint. With <see cref="BlueprintSelection.Send"/>
	/// set, the copy is also queued to go back to the caller at the policy's transfer rate.
	/// </summary>
	public static BlueprintResult Copy( BlueprintSelection request )
	{
		var policy = BlueprintPolicy.Current();
		var caller = request?.Caller;
		var refused = CheckCaller( caller, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		BlueprintCallers.Prune();
		var session = BlueprintCallers.For( caller );

		// The point is the copy origin for both kinds of copy, and the area's centre: it must be a real place.
		if ( !BlueprintPlacement.IsFinite( request.Point ) ) return BlueprintResult.Refuse( "blueprint.refuse.no_target" );

		var canAccess = request.CanAccess ?? (( GameObject go ) => OwnableExtensions.HasAccess( go, caller ));
		if ( request.Area )
		{
			if ( !request.Player.IsValid() ) return BlueprintResult.Refuse( "blueprint.refuse.unavailable" );
			if ( !(request.Player.WorldPosition.Distance( request.Point ) <= policy.MaxCopyDistance) ) return BlueprintResult.Refuse( "blueprint.refuse.too_far" );
		}
		else
		{
			if ( !request.Target.IsValid() ) return BlueprintResult.Refuse( "blueprint.refuse.no_target" );
			if ( ToolMode.IsWorldObject( request.Target ) ) return BlueprintResult.Refuse( "blueprint.refuse.no_target" );

			// A root waiting for removal (any addon's undo or cancel) is out of reach.
			if ( BlueprintSelector.IsLeaving( request.Target ) ) return BlueprintResult.Refuse( "blueprint.refuse.no_target" );
			if ( !canAccess( request.Target ) || !BlueprintBuildGuard.Allows( caller, request.Target, true ) || !BlueprintLeftOut.Selectable( request.Target, caller ) ) return BlueprintResult.Refuse( "blueprint.refuse.not_yours" );
		}

		// One copy coming back at a time: a cooldown alone would let downloads pile up. That also goes
		// for the player's last copy still being made in the Copy lane.
		if ( session.Download.IsActive ) return BlueprintResult.Refuse( "blueprint.refuse.downloading" );
		if ( session.CopyJob is { IsDone: false } ) return BlueprintResult.Refuse( "blueprint.refuse.downloading" );

		// A copy is a small request that makes the host serialize up to MaxObjects objects and send
		// up to MaxChars back, so it is rate limited like a paste, per player and for the server.
		if ( RealTime.Now - session.LastCopy < policy.CopyCooldown ) return BlueprintResult.Refuse( "blueprint.refuse.copy_cooldown" );
		var driver = BlueprintPasteDriver.For( Game.ActiveScene );
		if ( driver is null ) return BlueprintResult.Refuse( "blueprint.refuse.unavailable" );
		if ( !driver.TakeCopySlot( RealTime.Now, policy.CopiesPerSecondTotal ) ) return BlueprintResult.Refuse( "blueprint.refuse.server_busy" );
		session.LastCopy = RealTime.Now;

		// The whole selection is counted, so a build over the limit hears how many it has.
		var cap = 0;
		// Connected copies share one index of the scene's joints, built at most once a second.
		// Typed and assigned apart: the script runtime may take a conditional's type from its null arm.
		Dictionary<GameObject, List<GameObject>> links = null;
		if ( !request.Area || request.AreaConnected ) links = driver.JointLinks();
		// Remembers that something was someone else's, so the player can be told.
		var others = new HashSet<GameObject>();
		bool Mine( GameObject go )
		{
			var allowed = canAccess( go );
			if ( !allowed ) others.Add( go );
			return allowed;
		}

		var unsupported = 0;
		void Blocked() => unsupported++;

		var objects = request.Area
			? BlueprintSelector.Area( Game.ActiveScene, BlueprintSelector.AreaBox( request.Point, request.AreaSize, policy.MaxAreaSize ), request.AreaConnected, Mine, cap, links, Blocked )
			: BlueprintSelector.Connected( request.Target, Mine, cap, links, Blocked );

		if ( objects.Count > policy.MaxObjects )
		{
			BlueprintOnce.Counted["count"] = objects.Count.ToString();
			return BlueprintResult.Refuse( "blueprint.refuse.too_many" );
		}
		// Asked after the cap, so a refused copy never asks more than it may hold.
		foreach ( var go in objects.Where( x => !BlueprintLeftOut.Selectable( x, caller ) ).ToList() )
		{
			objects.Remove( go );
			others.Add( go );
		}
		if ( objects.Count == 0 ) return BlueprintResult.Refuse( others.Count > 0 ? "blueprint.refuse.not_yours" : "blueprint.refuse.nothing_selected" );

		// Serializing costs the host by the object: all players' copies together serialize only so many
		// objects a second.
		if ( !driver.TakeCopyObjects( RealTime.Now, objects.Count ) ) return BlueprintResult.Refuse( "blueprint.refuse.server_busy" );

		// Nothing is serialized here: the selection goes to the Copy lane, which serializes it a slice
		// of roots at a time (BlueprintCopyJob) and runs the checks at its end. The player is told it
		// is being made, and watches its progress like a paste's. The build guard is asked about each collected
		// object there, a slice at a time: asking for all of them here made a big copy's request slow.
		var origin = BlueprintPlacement.Origin( request.Point, request.Yaw );
		var job = new BlueprintCopyJob( Game.ActiveScene, session, caller, objects, origin, request.Send ) { Access = canAccess, LeftOut = others.Count, Unsupported = unsupported };
		session.CopyJob = job;
		driver.EnqueueCopy( job );

		return new BlueprintResult { Count = 0, Total = objects.Count, Copying = true };
	}

	static bool OverHeld( BlueprintPolicy policy, long chars ) => policy.MaxHeldCharsTotal > 0 && chars > policy.MaxHeldCharsTotal;

	/// <summary>
	/// Whether the host has room for <paramref name="session"/>'s new upload of <paramref name="length"/>
	/// characters: fewer than <see cref="BlueprintPolicy.MaxConcurrentUploads"/> other players uploading, and
	/// everything held for all players within <see cref="BlueprintPolicy.MaxHeldCharsTotal"/> (the caller's own
	/// blueprint and upload are replaced, so don't count). Null, or <c>server_busy</c>.
	/// </summary>
	public static string UploadRoom( BlueprintCaller session, int length, BlueprintPolicy policy )
	{
		var maxUploads = policy.MaxConcurrentUploads;
		if ( maxUploads > 0 && BlueprintCallers.Uploading( session ) >= maxUploads ) return "blueprint.refuse.server_busy";
		if ( OverHeld( policy, BlueprintCallers.HeldChars( session ) + Math.Max( 0, length ) ) ) return "blueprint.refuse.server_busy";
		return null;
	}

	/// <summary>
	/// Whether the host has room to hold <paramref name="session"/>'s new copy of <paramref name="length"/>
	/// characters within <see cref="BlueprintPolicy.MaxHeldCharsTotal"/>: the caller's old blueprint is
	/// replaced, so doesn't count, their upload still coming in does. Null, or <c>server_busy</c>.
	/// </summary>
	public static string CopyRoom( BlueprintCaller session, int length, BlueprintPolicy policy )
	{
		var held = BlueprintCallers.HeldChars( session ) + (session?.Upload.ReservedChars ?? 0) + Math.Max( 0, length );
		return OverHeld( policy, held ) ? "blueprint.refuse.server_busy" : null;
	}

	/// <summary>
	/// Starts an upload of <paramref name="length"/> characters in <paramref name="count"/> chunks.
	/// </summary>
	public static BlueprintResult UploadBegin( Connection caller, int length, int count )
	{
		var policy = BlueprintPolicy.Current();
		var refused = CheckCaller( caller, policy );
		if ( refused is not null )
		{
			BlueprintCallers.DropUpload( caller );
			return BlueprintResult.Refuse( refused );
		}

		BlueprintCallers.Prune();
		BlueprintPasteDriver.For( Game.ActiveScene );
		var session = BlueprintCallers.For( caller );
		// A new upload id supersedes the previous stream even if this start is refused.
		session.Upload.Reset();
		if ( session.IsPasting ) return BlueprintResult.Refuse( "blueprint.refuse.busy" );

		// Each accepted upload makes the host read a whole blueprint and start installing its packages,
		// so uploads are rate limited like copies. A refused start drops the upload still coming in.
		if ( RealTime.Now - session.LastUpload < policy.UploadCooldown )
			return BlueprintResult.Refuse( "blueprint.refuse.upload_cooldown" );

		// Uploads of all players together stay within the server's transfer rate, and what the host
		// keeps within its memory cap. The caller's own blueprint and upload are replaced, so don't count.
		refused = UploadRoom( session, length, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		refused = session.Upload.Begin( length, count, policy.MaxChars, policy.ChunkChars );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		session.LastUpload = RealTime.Now;
		return new BlueprintResult { Total = count };
	}

	/// <summary>
	/// Adds an upload chunk. After the last one the blueprint is checked and becomes the caller's.
	/// Chunks arriving faster than the policy's transfer rate end the upload.
	/// </summary>
	public static BlueprintResult UploadChunk( Connection caller, int index, string chunk )
	{
		var policy = BlueprintPolicy.Current();
		var refused = CheckCaller( caller, policy );
		if ( refused is not null )
		{
			BlueprintCallers.DropUpload( caller );
			return BlueprintResult.Refuse( refused );
		}

		var session = BlueprintCallers.For( caller );
		var upload = session.Upload;

		// The owner paces itself at this rate and may burst a second of it; the host allows two seconds,
		// so network jitter doesn't refuse an honest upload.
		var rate = policy.TransferCharsPerSecond;
		if ( rate > 0 && upload.IsActive )
		{
			session.UploadRate.Refill( RealTime.Now, rate, Math.Max( 2.0 * rate, policy.ChunkChars ) );
			if ( !session.UploadRate.TrySpend( chunk?.Length ?? 0 ) )
			{
				upload.Reset();
				return BlueprintResult.Refuse( "blueprint.refuse.too_fast" );
			}
		}

		refused = upload.Add( index, chunk );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );
		if ( !upload.IsComplete ) return new BlueprintResult { Count = index + 1 };

		var text = upload.Text();
		upload.Reset();

		var data = BlueprintData.Read( text );
		if ( data is null || data.Count == 0 ) return BlueprintResult.Refuse( "blueprint.refuse.bad_file" );

		// Before the clip exists: making one starts installing the packages the file names.
		refused = ContentRefusal( data, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		session.Clip = new BlueprintClip( data );
		return new BlueprintResult { Count = data.Count, Total = data.Count, Done = true };
	}

	/// <summary>
	/// Starts a paste of the caller's blueprint. Reach, scale and real numbers are checked on the
	/// blueprint's own transforms first, and the objects it would make the host read are taken from the
	/// caller's read allowance. Nothing is read in the request: the paste always goes in line (Count 0 of
	/// Total) and the runner reads it on the following steps, on its owner's turns, within the Paste lane.
	/// The player is told it is queued only when a paste is ahead of it or no run slot is free.
	/// </summary>
	public static BlueprintResult Paste( BlueprintPasteRequest request )
	{
		var expiresAtMs = BlueprintClock.Now() + BlueprintPolicy.MaxPasteSeconds * 1000.0;
		var policy = BlueprintPolicy.Current();
		var caller = request?.Caller;
		var refused = CheckCaller( caller, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		BlueprintCallers.Prune();
		var session = BlueprintCallers.For( caller );
		var clip = session.Clip;
		if ( clip is null ) return BlueprintResult.Refuse( "blueprint.refuse.no_copy" );
		refused = BlueprintClip.PackageRefusal( clip.IsReady, clip.Spawner.Loading is { IsCompleted: true } );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );
		if ( session.IsPasting ) return BlueprintResult.Refuse( "blueprint.refuse.busy" );
		if ( RealTime.Now - session.LastPaste < policy.PasteCooldown ) return BlueprintResult.Refuse( "blueprint.refuse.cooldown" );

		// The limits may have tightened since the blueprint was copied or uploaded.
		refused = ContentRefusal( clip.Data, policy ) ?? PlacementRefusal( request, clip.Data, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );
		var placement = Placement( request, clip.Data );

		// The aim point is only where the origin goes: the file says where each object sits around it,
		// and an upload can say anything. Every object must be in reach, real numbers and not too large,
		// checked on the blueprint's own transforms before anything is read.
		var shape = clip.Shape;
		if ( shape.Roots == 0 ) return BlueprintResult.Refuse( "blueprint.refuse.empty" );
		var from = request.Player.WorldPosition;
		refused = shape.Check( placement, from, policy.MaxPasteDistance, policy.MaxScale );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		var scene = Game.ActiveScene;
		// Aim supplies only a position. No existing surface is edited or joined to the new roots.
		var spawner = clip.Spawner;
		if ( !BlueprintSpawnEvents.Allow( scene, spawner, placement, caller ) )
		{
			// A spawn listener refuses the whole paste: none of it is placed.
			if ( BlueprintOnce.Fresh( caller, "blueprint.notice.held" ) )
			{
				var held = BlueprintSandboxLimits.Held( clip.Data.Objects );
				held["count"] = clip.Data.Count.ToString();
				Notices.SendLocalizedNotice( caller, "info", BlueprintLook.Accent, "#blueprint.notice.held", held, 8 );
			}

			return BlueprintResult.Refuse( "blueprint.refuse.not_allowed" );
		}

		var driver = BlueprintPasteDriver.For( scene );
		if ( driver is null ) return BlueprintResult.Refuse( "blueprint.refuse.unavailable" );

		// Reading is the costly part of a paste, and the file decides how big it is: each player's pastes
		// may make the host read only so many objects a minute.
		if ( !session.TakeReads( RealTime.Now, clip.Data.TotalObjects ) ) return BlueprintResult.Refuse( "blueprint.refuse.cooldown" );

		var job = new BlueprintPasteJob( scene, caller, clip.Data, placement, request.Frozen, request.KeepConstraints )
		{
			ExpiresAtMs = expiresAtMs, Admission = session, Clusters = clip.Clusters, MeasureFrom = from
		};
		if ( job.Expired( BlueprintClock.Now() ) ) return BlueprintResult.Refuse( BlueprintPasteJob.TimeoutReason );
		job.OnPrepared = ( BlueprintPasteJob read ) => Accept( read, request, spawner, placement, from );

		session.Job = job;
		session.LastPaste = RealTime.Now;
		var wait = driver.QueuedCount > 0 || !driver.HasSlot();
		driver.Enqueue( job );
		if ( !wait ) return new BlueprintResult { Count = 0, Total = job.Total };

		Notices.SendLocalizedNotice( caller, "schedule", BlueprintLook.Accent, "#blueprint.queued",
			new Dictionary<string, string> { { "ahead", (driver.Position( job ) - 1).ToString() } }, 3 );
		return new BlueprintResult { Count = 0, Total = job.Total };
	}

	// A paste that was just read: the checks on what the engine really made, then undo and spawn events.
	// Reach is measured from where the player stood when they asked, also for a paste read later. A paste
	// whose undo entry can't be made (its player died or put the toolgun away before it was read) is
	// dropped: nothing may reach the world that its player can't undo.
	static string Accept( BlueprintPasteJob job, BlueprintPasteRequest request, DuplicatorSpawner spawner, Transform placement, Vector3 from )
	{
		var policy = BlueprintPolicy.Current();

		// Written so a NaN fails each check: NaN > max is false, but !(NaN <= max) is true.
		// Measured group by group while the paste was read, so nothing walks the whole paste again here.
		if ( !job.MeasuredFinite ) return "blueprint.refuse.bad_file";
		if ( !(job.MeasuredFarthest <= policy.MaxPasteDistance) ) return "blueprint.refuse.too_far";

		// Reach only measures where objects sit, so one huge object could still cover the map.
		if ( !(job.MeasuredScale <= policy.MaxScale) ) return "blueprint.refuse.too_large";

		var scene = Game.ActiveScene;
		if ( job.StopIfExpired() ) return job.Refusal;
		var denied = job.AdmissionRefusal();
		if ( denied is not null ) return denied;
		if ( request.OnUndo is not null )
		{
			// One object in the undo history per paste: the root itself, or a bundle of every root.
			var bundle = job.Roots.Count == 1 ? null : BlueprintUndoBundle.Create( scene, job.Roots, job.OwnerId );
			var undo = bundle is null ? job.Roots[0] : bundle.GameObject;
			job.Bundle = bundle;
			if ( job.StopIfExpired() ) return job.Refusal;
			var registered = request.OnUndo( undo );
			if ( job.StopIfExpired() ) return job.Refusal;
			if ( !registered )
			{
				bundle?.GameObject.DestroyImmediate();
				job.Bundle = null;
				return "blueprint.refuse.dropped";
			}
		}

		Warmup( job, scene, spawner );
		if ( job.StopIfExpired() ) return job.Refusal;
		denied = job.AdmissionRefusal();
		if ( denied is not null ) return denied;
		request.OnCreated?.Invoke( job.Roots.ToList() );
		if ( job.StopIfExpired() ) return job.Refusal;
		denied = job.AdmissionRefusal();
		if ( denied is not null ) return denied;
		BlueprintSpawnEvents.Spawned( scene, spawner, placement, request.Caller, job.Roots );
		return null;
	}

	// Sandbox's Duplicator builds building block models before it pastes them. BuilderPolicy already
	// refused this paste through the spawn events if the player may not build.
	static void Warmup( BlueprintPasteJob job, Scene scene, DuplicatorSpawner spawner )
	{
		var keys = spawner?.BuilderBlocks?.Keys;
		if ( keys is null || keys.Count == 0 ) return;

		var queue = scene.GetSystem<BuilderBuildQueue>();
		if ( queue is not null ) job.StartWarmup( queue, keys );
	}

	static string PlacementRefusal( BlueprintPasteRequest request, BlueprintData data, BlueprintPolicy policy )
	{
		if ( !request.Player.IsValid() && (request.AtOriginal || request.Point is not null) ) return "blueprint.refuse.unavailable";

		if ( request.AtOriginal )
		{
			if ( !policy.AllowOriginalPosition ) return "blueprint.refuse.original_off";
			return data.Origin is null ? "blueprint.refuse.no_origin" : null;
		}

		if ( request.Point is not { } point ) return "blueprint.refuse.no_target";
		if ( !BlueprintPlacement.IsFinite( point ) ) return "blueprint.refuse.no_target";
		if ( !(request.Player.WorldPosition.Distance( point ) <= policy.MaxPasteDistance) ) return "blueprint.refuse.too_far";
		return null;
	}

	// Where the blueprint's origin goes, once PlacementRefusal has passed.
	static Transform Placement( BlueprintPasteRequest request, BlueprintData data )
	{
		if ( request.AtOriginal ) return data.Origin ?? global::Transform.Zero;
		return BlueprintPlacement.OnSurface( request.Point ?? Vector3.Zero, request.Yaw, data.Bounds );
	}

	/// <summary>
	/// The caller's queued or running paste, or the copy being made for them: Count of Total, Copying
	/// for a copy in the Copy lane, Done when none of theirs is going.
	/// </summary>
	public static BlueprintResult Progress( Connection caller )
	{
		var session = BlueprintCallers.For( caller );
		if ( session is null ) return new BlueprintResult { Done = true };

		var job = session.Job;
		if ( job is { IsDone: false } ) return new BlueprintResult { Count = job.Spawned, Total = job.Total, Done = job.IsDone };

		var copy = session.CopyJob;
		if ( copy is { IsDone: false } ) return new BlueprintResult { Count = copy.Done, Total = copy.Total, Copying = true };

		return new BlueprintResult { Done = true };
	}

	/// <summary>
	/// Forgets the caller's blueprint, upload and download still queued.
	/// </summary>
	public static BlueprintResult Clear( Connection caller )
	{
		var session = BlueprintCallers.For( caller );
		if ( session is null ) return BlueprintResult.Refuse( "blueprint.refuse.unavailable" );

		// A staged copy must not refill the clipboard after an explicit clear.
		session.CopyJob?.Stop();
		session.Clip = null;
		session.Upload.Reset();
		session.Download.Reset();
		return new BlueprintResult { Done = true };
	}

	/// <summary>
	/// What a blueprint holds, checked for every copy (also at the end of a sliced one, from
	/// <see cref="BlueprintCopyJob"/>), upload and paste: its roots, every object in all, and the cloud
	/// packages the host would install for it.
	/// </summary>
	public static string ContentRefusal( BlueprintData data, BlueprintPolicy policy )
	{
		if ( data.Count > policy.MaxObjects || data.TotalObjects > policy.MaxTotalObjects )
		{
			BlueprintOnce.Counted["count"] = (data.Count > policy.MaxObjects ? data.Count : data.TotalObjects).ToString();
			return "blueprint.refuse.too_many";
		}

		if ( data.Packages.Count > policy.MaxPackages )
		{
			BlueprintOnce.Counted["count"] = data.Packages.Count.ToString();
			return "blueprint.refuse.too_many_packages";
		}
		if ( !BlueprintCircuitFormat.Allowed( data.Objects ) ) return "blueprint.refuse.not_allowed";
		return null;
	}

	static string CheckCaller( Connection caller, BlueprintPolicy policy )
	{
		if ( caller is null ) return "blueprint.refuse.unavailable";
		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return "blueprint.refuse.not_allowed";
		return policy.Allow?.Invoke( caller );
	}
}
