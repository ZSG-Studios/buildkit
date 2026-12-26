//
// Host only. One copy, made in the runner's Copy lane a slice of roots at a time. The copy RPC only
// checks, selects and answers (BlueprintServerHost), then hands its selected roots here and the job
// makes the copy over the next steps: each step serializes at most CopySliceRoots roots with
// DuplicationData.CreateFromObjects around one origin, recording each slice's own JSON as it goes, so
// no step ever writes the whole text; once every root is done, the merged blueprint is walked for its
// groups a batch at a time, and one root of more than MaxGroupObjects objects, which no paste could
// read in one piece, refuses the copy with group_too_big. At the end the same checks run as a one-shot copy
// (MaxChars, room to hold it, content), the blueprint is held and its download starts.
// Missing roots are skipped before serialization. Every serialized source must remain accessible.
//

/// <summary>
/// One copy of a selection, serialized over the next steps in the Copy lane.
/// </summary>
public sealed class BlueprintCopyJob
{
	readonly Scene scene;
	readonly BlueprintCaller session;
	readonly Connection owner;
	readonly List<GameObject> objects;
	readonly List<GameObject> serialized = new();
	internal System.Func<GameObject, bool> Access { get; set; }
	// The roots outside the copy that something in it was joined, linked or wired to.
	readonly HashSet<GameObject> outside = new();

	/// <summary>How many objects the selection left out as they can't be copied.</summary>
	public int Unsupported { get; set; }

	/// <summary>How many objects of others the selection left out.</summary>
	internal int LeftOut { get; set; }
	// A part in the copy had a wire or link to something that isn't in it.
	bool cut;
	HashSet<Guid> inside;
	Dictionary<Guid, GameObject> sceneObjects;

	bool Allowed( GameObject go ) => go.IsValid() && !go.IsDestroyed && go.Scene == scene
		&& !BlueprintSelector.IsLeaving( go )
		&& (Access?.Invoke( go ) ?? OwnableExtensions.HasAccess( go, owner ))
		&& BlueprintBuildGuard.Allows( owner, go, true )
		&& BlueprintLeftOut.Selectable( go, owner );
	readonly Transform origin;
	readonly System.Func<BlueprintChunk, bool> send;
	BlueprintClip previous;
	BlueprintCopyMerge merge;
	BlueprintShape shape;
	BlueprintClusters groups;
	List<GameObject> slice;
	List<string> texts;
	string text;
	BlueprintData data;
	BlueprintClip prepared;
	int next;

	/// <summary>
	/// The next metered item. Finishing the root count alone does not publish a copy.
	/// </summary>
	public string Phase => IsDone ? "done" : merge is null || next < objects.Count ? "roots"
		: groups is null || !groups.IsComplete ? "groups" : text is null ? "text"
		: data is null ? "validate" : prepared is null ? "prepare" : "publish";

	/// <summary>
	/// The id of the connection the copy belongs to.
	/// </summary>
	public Guid OwnerId => owner?.Id ?? Guid.Empty;

	/// <summary>
	/// How many selected roots are serialized so far, of <see cref="Total"/>.
	/// </summary>
	public int Done => next;

	/// <summary>
	/// How many roots the copy was given.
	/// </summary>
	public int Total => objects.Count;

	/// <summary>
	/// How many slices were serialized so far.
	/// </summary>
	public int Slices { get; private set; }

	/// <summary>
	/// True once the copy finished, was refused or was dropped.
	/// </summary>
	public bool IsDone { get; private set; }

	/// <summary>
	/// The refusal that ended the copy in the lane, or null. The player is told as one line either way.
	/// </summary>
	public string Refusal { get; private set; }

	/// <summary>
	/// A copy of <paramref name="objects"/> (held, not changed) around <paramref name="origin"/> for
	/// <paramref name="owner"/>, its download sent through <paramref name="send"/> once it is done
	/// (null holds it only).
	/// </summary>
	public BlueprintCopyJob( Scene scene, BlueprintCaller session, Connection owner, List<GameObject> objects, Transform origin, System.Func<BlueprintChunk, bool> send )
	{
		this.scene = scene;
		this.session = session;
		previous = session?.Clip;
		this.owner = owner;
		this.objects = objects;
		this.origin = origin;
		this.send = send;
	}

	/// <summary>
	/// One metered turn: a root slice, a group batch, text assembly, validation or publication.
	/// The driver charges each item and checks its budget before starting another.
	/// </summary>
	public bool Step( int sliceRoots )
	{
		if ( !Current() ) return true;
		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return Finish( "blueprint.refuse.not_allowed" );

		var policy = BlueprintPolicy.Current();
		if ( merge is not null && next >= objects.Count ) return CompleteStep( policy );

		// Only a copy that gets a turn needs serialization buffers. The driver
		// charges their creation to this slice. A failed shape append stays null.
		if ( merge is null )
		{
			shape = new BlueprintShape();
			slice = new List<GameObject>( Math.Min( objects.Count, Math.Max( 0, sliceRoots ) ) );
			texts = new List<string>();
			merge = new BlueprintCopyMerge();
			inside = BlueprintLeftOut.Ids( objects );
			sceneObjects = BlueprintLeftOut.SceneObjects( scene );
		}

		// Recheck this batch before serialization and the entire set before publication.
		slice.Clear();
		while ( slice.Count < sliceRoots && next < objects.Count )
		{
			var go = objects[next++];
			if ( !go.IsValid() || go.IsDestroyed || BlueprintRemoval.IsPending( go ) ) continue;
			if ( !Allowed( go ) ) return Finish( "blueprint.refuse.not_yours" );
			slice.Add( go );
			serialized.Add( go );
		}

		if ( slice.Count > 0 )
		{
			Slices++;
			var made = DuplicationData.CreateFromObjects( slice, origin );
			if ( IsDone ) return true;
			cut |= BlueprintLeftOut.Prune( made.Objects, inside, sceneObjects, outside );
			texts.Add( made.Objects.ToJsonString() );
			// Append before the merge moves the nodes out of this slice.
			if ( shape is not null && !shape.Append( made.Objects, policy.MaxGroupObjects ) ) shape = null;
			merge.Append( made );
		}

		return false;
	}

	// An intervening upload or a replacement job wins. Never clear the replacement's slot.
	bool Current()
	{
		if ( IsDone ) return false;
		if ( session is not null && session.CopyJob == this && session.Clip == previous ) return true;
		Stop();
		return false;
	}

	bool CompleteStep( BlueprintPolicy policy )
	{
		groups ??= new BlueprintClusters();
		if ( !groups.IsComplete )
		{
			groups.GroupCap = policy.MaxGroupObjects;
			if ( !groups.Step( merge.Data.Objects, null, Math.Max( 1, policy.CopySliceRoots ) ) ) return false;
			if ( groups.UnsupportedCircuit ) return Finish( BlueprintCircuitFormat.Refusal );
			if ( groups.TooBig ) return Finish( "blueprint.refuse.group_too_big" );
			if ( merge.Data.Objects.Count == 0 ) return Finish( "blueprint.refuse.nothing_selected" );
			return false;
		}

		if ( text is null )
		{
			text = merge.WriteText( texts, origin );
			texts = null;
			if ( text.Length > policy.MaxChars ) return Finish( "blueprint.refuse.too_big" );
			return false;
		}

		if ( data is null )
		{
			var room = Room( policy );
			if ( room is not null ) return Finish( room );
			data = BlueprintData.From( merge.WriteNode( origin ), text );
			if ( data is null ) return Finish( "blueprint.refuse.bad_file" );
			var invalid = BlueprintServerHost.ContentRefusal( data, policy );
			if ( invalid is not null ) return Finish( invalid );
			return false;
		}

		// Sandbox lazily parses the entire JSON for BuilderPolicy. Building the clip and filling that cache is
		// a step of its own, so the step that publishes holds only the checks and the swap. All spawn
		// listeners still run on every paste.
		if ( prepared is null )
		{
			var made = new BlueprintClip( data, shape );
			var blocks = made.Spawner.BuilderBlocks;
			if ( IsDone ) return true;
			prepared = made;
			return false;
		}

		// No yield from the last checks through package setup, clipboard swap and download.
		if ( !Attached() ) return true;
		var refused = policy.Allow?.Invoke( owner );
		if ( !Attached() ) return true;
		var revision = BlueprintGameItems.Revision();
		refused ??= Room( policy ) ?? BlueprintServerHost.ContentRefusal( data, policy );
		if ( refused is not null ) return Finish( refused );

		foreach ( var go in serialized )
			if ( !Allowed( go ) ) return Finish( "blueprint.refuse.not_yours" );
		if ( !Attached() ) return true;

		if ( revision != BlueprintGameItems.Revision() && !BlueprintCircuitFormat.Allowed( data.Objects ) )
			return Finish( "blueprint.refuse.not_allowed" );
		session.Clip = prepared;
		if ( Unsupported > 0 && BlueprintOnce.Fresh( owner, "blueprint.notice.unsupported" ) )
			Notices.SendLocalizedNotice( owner, "info", BlueprintLook.Accent, "#blueprint.notice.unsupported", new Dictionary<string, string> { { "count", Unsupported.ToString() } }, 4 );
		if ( LeftOut > 0 && BlueprintOnce.Fresh( owner, "blueprint.notice.others" ) )
			Notices.SendLocalizedNotice( owner, "info", BlueprintLook.Accent, "#blueprint.notice.others", new Dictionary<string, string> { { "count", LeftOut.ToString() } }, 4 );
		else if ( cut && BlueprintOnce.Fresh( owner, "blueprint.notice.outside" ) )
			Notices.SendLocalizedNotice( owner, "info", BlueprintLook.Accent, "#blueprint.notice.outside", new Dictionary<string, string> { { "count", Math.Max( 1, outside.Count ).ToString() } }, 4 );

		if ( send is not null )
		{
			session.Download.Start( text, policy.ChunkChars, send );

			// What the rates allow goes at once, so a small copy arrives without waiting for a tick.
			BlueprintPasteDriver.Find( scene )?.SendDownloads( RealTime.Now );
		}

		return Finish( null );
	}

	bool Attached()
	{
		if ( !Current() ) return false;
		if ( BlueprintOwners.Connected( OwnerId ) && BlueprintCallers.For( owner ) == session ) return true;
		Stop();
		return false;
	}



	string Room( BlueprintPolicy policy )
	{
		if ( text.Length > policy.MaxChars ) return "blueprint.refuse.too_big";
		return BlueprintServerHost.CopyRoom( session, text.Length, policy );
	}

	// Ends the job and frees the session's slot. A refusal goes to its player as one line.
	bool Finish( string refusal )
	{
		Stop();
		Refusal = refusal;
		if ( refusal is not null ) BlueprintOnce.Refuse( owner, refusal );
		return true;
	}

	/// <summary>
	/// Drops the copy without a refusal: its player left, or the scene is ending.
	/// </summary>
	public void Stop()
	{
		if ( IsDone ) return;

		IsDone = true;
		Refusal = null;
		previous = null;
		merge = null;
		groups = null;
		shape = null;
		slice = null;
		sceneObjects = null;
		serialized.Clear();
		Access = null;
		texts = null;
		text = null;
		data = null;
		prepared = null;
		if ( session is not null && session.CopyJob == this ) session.CopyJob = null;
	}
}
