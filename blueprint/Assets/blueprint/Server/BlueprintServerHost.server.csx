//
// Host only: this file runs on the host and is never sent to clients.
// Every Blueprint rule and action is decided here. Startup code below plugs it into BlueprintHost.
//

BlueprintHost.Hooks().Copy = ( BlueprintSelection request ) => BlueprintServerHost.Copy( request );
BlueprintHost.Hooks().UploadBegin = ( Connection caller, int length, int count ) => BlueprintServerHost.UploadBegin( caller, length, count );
BlueprintHost.Hooks().UploadChunk = ( Connection caller, int index, string chunk ) => BlueprintServerHost.UploadChunk( caller, index, chunk );
BlueprintHost.Hooks().Paste = ( BlueprintPasteRequest request ) => BlueprintServerHost.Paste( request );
BlueprintHost.Hooks().Progress = ( Connection caller ) => BlueprintServerHost.Progress( caller );
BlueprintHost.Hooks().Clear = ( Connection caller ) => BlueprintServerHost.Clear( caller );

/// <summary>
/// The host side of Blueprint: copy, transfer and paste, each checked against <see cref="BlueprintPolicy"/>.
/// </summary>
public static class BlueprintServerHost
{
	/// <summary>
	/// Copies the request's selection into the caller's blueprint.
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
			if ( !canAccess( request.Target ) ) return BlueprintResult.Refuse( "blueprint.refuse.not_yours" );
		}

		// A copy is a small request that makes the host serialize up to MaxObjects objects and send
		// up to MaxChars back, so it is rate limited like a paste.
		if ( RealTime.Now - session.LastCopy < policy.CopyCooldown ) return BlueprintResult.Refuse( "blueprint.refuse.copy_cooldown" );
		session.LastCopy = RealTime.Now;

		var objects = request.Area
			? BlueprintSelector.Area( Game.ActiveScene, BlueprintSelector.AreaBox( request.Point, request.AreaSize, policy.MaxAreaSize ), request.AreaConnected, canAccess )
			: BlueprintSelector.Connected( request.Target, canAccess );

		if ( objects.Count == 0 ) return BlueprintResult.Refuse( "blueprint.refuse.nothing_selected" );
		if ( objects.Count > policy.MaxObjects ) return BlueprintResult.Refuse( "blueprint.refuse.too_many" );

		var origin = BlueprintPlacement.Origin( request.Point, request.Yaw );
		var text = BlueprintData.Write( DuplicationData.CreateFromObjects( objects, origin ), origin );
		if ( text.Length > policy.MaxChars ) return BlueprintResult.Refuse( "blueprint.refuse.too_big" );

		var data = BlueprintData.Read( text );
		if ( data is null ) return BlueprintResult.Refuse( "blueprint.refuse.bad_file" );
		refused = ContentRefusal( data, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		session.Clip = new BlueprintClip( data );
		return new BlueprintResult { Count = data.Count, Total = data.Count, Text = text, Done = true };
	}

	/// <summary>
	/// Starts an upload of <paramref name="length"/> characters in <paramref name="count"/> chunks.
	/// </summary>
	public static BlueprintResult UploadBegin( Connection caller, int length, int count )
	{
		var policy = BlueprintPolicy.Current();
		var refused = CheckCaller( caller, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		BlueprintCallers.Prune();
		var session = BlueprintCallers.For( caller );
		if ( session.IsPasting ) return BlueprintResult.Refuse( "blueprint.refuse.busy" );

		// Each accepted upload makes the host read a whole blueprint and start installing its packages,
		// so uploads are rate limited like copies. A refused start drops the upload still coming in.
		if ( RealTime.Now - session.LastUpload < policy.UploadCooldown )
		{
			session.Upload.Reset();
			return BlueprintResult.Refuse( "blueprint.refuse.upload_cooldown" );
		}

		refused = session.Upload.Begin( length, count, policy.MaxChars, policy.ChunkChars );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		session.LastUpload = RealTime.Now;
		return new BlueprintResult { Total = count };
	}

	/// <summary>
	/// Adds an upload chunk. After the last one the blueprint is checked and becomes the caller's.
	/// </summary>
	public static BlueprintResult UploadChunk( Connection caller, int index, string chunk )
	{
		var policy = BlueprintPolicy.Current();
		var refused = CheckCaller( caller, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		var upload = BlueprintCallers.For( caller ).Upload;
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

		BlueprintCallers.For( caller ).Clip = new BlueprintClip( data );
		return new BlueprintResult { Count = data.Count, Total = data.Count, Done = true };
	}

	/// <summary>
	/// Starts a queued paste of the caller's blueprint.
	/// </summary>
	public static BlueprintResult Paste( BlueprintPasteRequest request )
	{
		var policy = BlueprintPolicy.Current();
		var caller = request?.Caller;
		var refused = CheckCaller( caller, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		BlueprintCallers.Prune();
		var session = BlueprintCallers.For( caller );
		var clip = session.Clip;
		if ( clip is null ) return BlueprintResult.Refuse( "blueprint.refuse.no_copy" );
		if ( clip.IsFailed ) return BlueprintResult.Refuse( "blueprint.refuse.packages" );
		if ( !clip.IsReady ) return BlueprintResult.Refuse( "blueprint.refuse.loading" );
		if ( session.IsPasting ) return BlueprintResult.Refuse( "blueprint.refuse.busy" );
		if ( RealTime.Now - session.LastPaste < policy.PasteCooldown ) return BlueprintResult.Refuse( "blueprint.refuse.cooldown" );
		if ( policy.MaxRunningPastes > 0 && BlueprintPasteDriver.Running( Game.ActiveScene ) >= policy.MaxRunningPastes ) return BlueprintResult.Refuse( "blueprint.refuse.server_busy" );

		// The limits may have tightened since the blueprint was copied or uploaded.
		refused = ContentRefusal( clip.Data, policy ) ?? PlacementRefusal( request, clip.Data, policy );
		if ( refused is not null ) return BlueprintResult.Refuse( refused );
		var placement = Placement( request, clip.Data );

		var scene = Game.ActiveScene;
		if ( !BlueprintSpawnEvents.Allow( scene, clip.Spawner, placement, caller ) ) return BlueprintResult.Refuse( "blueprint.refuse.not_allowed" );

		var job = new BlueprintPasteJob( scene, caller, clip.Data, placement, request.Frozen, request.KeepConstraints );
		refused = job.Prepare();
		if ( refused is not null ) return BlueprintResult.Refuse( refused );

		// The aim point is only where the origin goes: the file says where each object sits around it,
		// and an upload can say anything. Every object the paste made must be in reach.
		// Written so a NaN fails each check: NaN > max is false, but !(NaN <= max) is true.
		if ( !job.IsFinite() )
		{
			job.Discard();
			return BlueprintResult.Refuse( "blueprint.refuse.bad_file" );
		}

		if ( !(job.FarthestFrom( request.Player.WorldPosition ) <= policy.MaxPasteDistance) )
		{
			job.Discard();
			return BlueprintResult.Refuse( "blueprint.refuse.too_far" );
		}

		// Reach only measures where objects sit, so one huge object could still cover the map.
		if ( !(job.LargestScale() <= policy.MaxScale) )
		{
			job.Discard();
			return BlueprintResult.Refuse( "blueprint.refuse.too_large" );
		}

		job.Warmup = Warmup( scene, clip.Spawner );

		request.OnCreated?.Invoke( job.Roots.ToList() );
		BlueprintSpawnEvents.Spawned( scene, clip.Spawner, placement, caller, job.Roots );

		session.Job = job;
		session.LastPaste = RealTime.Now;
		BlueprintPasteDriver.Start( scene, job, caller );
		return new BlueprintResult { Count = 0, Total = job.Total };
	}

	// Sandbox's Duplicator builds building block models before it pastes them. BuilderPolicy already
	// refused this paste through the spawn events if the player may not build.
	static System.Threading.Tasks.Task<bool> Warmup( Scene scene, DuplicatorSpawner spawner )
	{
		var keys = spawner?.BuilderBlocks?.Keys;
		if ( keys is null || keys.Count == 0 ) return null;

		var queue = scene.GetSystem<BuilderBuildQueue>();
		return queue is null ? null : queue.Prewarm( keys );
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
	/// The caller's running paste.
	/// </summary>
	public static BlueprintResult Progress( Connection caller )
	{
		var job = BlueprintCallers.For( caller )?.Job;
		if ( job is null ) return new BlueprintResult { Done = true };

		return new BlueprintResult { Count = job.Spawned, Total = job.Total, Done = job.IsDone };
	}

	/// <summary>
	/// Forgets the caller's blueprint and upload.
	/// </summary>
	public static BlueprintResult Clear( Connection caller )
	{
		var session = BlueprintCallers.For( caller );
		if ( session is null ) return BlueprintResult.Refuse( "blueprint.refuse.unavailable" );

		session.Clip = null;
		session.Upload.Reset();
		return new BlueprintResult { Done = true };
	}

	// What a blueprint holds, checked for every copy, upload and paste: its roots, every object in all,
	// and the cloud packages the host would install for it.
	static string ContentRefusal( BlueprintData data, BlueprintPolicy policy )
	{
		if ( data.Count > policy.MaxObjects || data.TotalObjects > policy.MaxTotalObjects ) return "blueprint.refuse.too_many";
		if ( data.Packages.Count > policy.MaxPackages ) return "blueprint.refuse.too_many_packages";
		return null;
	}

	static string CheckCaller( Connection caller, BlueprintPolicy policy )
	{
		if ( caller is null ) return "blueprint.refuse.unavailable";
		return policy.Allow?.Invoke( caller );
	}
}
