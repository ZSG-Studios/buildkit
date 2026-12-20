//
// Host only. One copy, made in the runner's Copy lane a slice of roots at a time. The copy RPC only
// checks, selects and answers (BlueprintServerHost), then hands its selected roots here and the job
// makes the copy over the next steps: each step serializes at most CopySliceRoots roots with
// DuplicationData.CreateFromObjects around one origin, recording each slice's own JSON as it goes, so
// no step ever writes the whole text; once every root is done, the merged blueprint is walked for its
// groups a batch at a time, and a group that can't be split and holds more than MaxGroupObjects
// objects refuses the copy with group_too_big. At the end the same checks run as a one-shot copy
// (MaxChars, room to hold it, content), the blueprint is held and its download starts.
// Selected roots that became invalid or pending removal in between are dropped from their slice.
//

using System.Text.Json.Nodes;

/// <summary>
/// One copy of a selection, serialized over the next steps in the Copy lane.
/// </summary>
public sealed class BlueprintCopyJob
{
	readonly Scene scene;
	readonly BlueprintCaller session;
	readonly Connection owner;
	readonly List<GameObject> objects;
	readonly Transform origin;
	readonly System.Func<BlueprintChunk, bool> send;
	BlueprintCopyMerge merge;
	BlueprintShape shape;
	BlueprintClusters groups;
	List<GameObject> slice;
	List<string> texts;
	int next;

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
		this.owner = owner;
		this.objects = objects;
		this.origin = origin;
		this.send = send;
	}

	/// <summary>
	/// One item of the Copy lane: serializes the next <paramref name="sliceRoots"/> selected roots as
	/// one batch, or, once every root is done, walks the next part of the merged blueprint for its
	/// groups, and finishes the copy when both are. Returns true once it is done.
	/// </summary>
	public bool Step( int sliceRoots )
	{
		if ( IsDone ) return true;

		var policy = BlueprintPolicy.Current();
		// Only a copy that gets a turn needs serialization buffers. The driver
		// charges their creation to this slice. A failed shape append stays null.
		if ( merge is null )
		{
			shape = new BlueprintShape();
			slice = new List<GameObject>( Math.Min( objects.Count, Math.Max( 0, sliceRoots ) ) );
			texts = new List<string>();
			merge = new BlueprintCopyMerge();
		}

		// The next batch of roots that are still there; the rest are dropped.
		slice.Clear();
		while ( slice.Count < sliceRoots && next < objects.Count )
		{
			var go = objects[next++];
			if ( go.IsValid() && !go.IsDestroyed && !BlueprintRemoval.IsPending( go ) ) slice.Add( go );
		}

		if ( slice.Count > 0 )
		{
			Slices++;
			var made = DuplicationData.CreateFromObjects( slice, origin );
			texts.Add( made.Objects.ToJsonString() );
			// Append before the merge moves the nodes out of this slice.
			if ( shape is not null && !shape.Append( made.Objects, policy.MaxGroupObjects ) ) shape = null;
			merge.Append( made );
		}

		if ( next < objects.Count ) return false;

		// Every root is serialized: the groups walk spreads over the next steps too.
		groups ??= new BlueprintClusters();
		groups.GroupCap = policy.MaxGroupObjects;
		if ( !groups.IsComplete && !groups.Step( merge.Data.Objects, null, Math.Max( 1, policy.CopySliceRoots ) ) ) return false;

		// A group no read order can split (a cycle of roots, or one root alone) that is bigger than the
		// cap would be one unbounded read on every paste of it: refuse the copy the same way a paste is.
		if ( groups.TooBig || ( policy.MaxGroupObjects > 0 && groups.Largest > policy.MaxGroupObjects ) ) return Finish( "blueprint.refuse.group_too_big" );
		if ( merge.Data.Objects.Count == 0 ) return Finish( "blueprint.refuse.nothing_selected" );

		var written = merge.WriteNode( origin );
		var text = merge.WriteText( texts, origin );
		if ( text.Length > policy.MaxChars ) return Finish( "blueprint.refuse.too_big" );

		var refused = BlueprintServerHost.CopyRoom( session, text.Length, policy );
		if ( refused is not null ) return Finish( refused );

		var data = BlueprintData.From( written, text );
		if ( data is null ) return Finish( "blueprint.refuse.bad_file" );

		refused = BlueprintServerHost.ContentRefusal( data, policy );
		if ( refused is not null ) return Finish( refused );

		// Sandbox lazily parses the entire JSON for BuilderPolicy. Populate that cache
		// in the metered copy lane. All spawn listeners still run on every paste.
		var clip = new BlueprintClip( data, shape );
		var blocks = clip.Spawner.BuilderBlocks;
		session.Clip = clip;

		if ( send is not null )
		{
			session.Download.Start( text, policy.ChunkChars, send );

			// What the rates allow goes at once, so a small copy arrives without waiting for a tick.
			BlueprintPasteDriver.Find( scene )?.SendDownloads( RealTime.Now );
		}

		return Finish( null );
	}

	// Ends the job and frees the session's slot. A refusal goes to its player as one line.
	bool Finish( string refusal )
	{
		IsDone = true;
		Refusal = refusal;
		if ( session is not null && session.CopyJob == this ) session.CopyJob = null;
		if ( refusal is not null ) BlueprintRefuse.Send( owner, refusal );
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
		if ( session is not null && session.CopyJob == this ) session.CopyJob = null;
	}
}
