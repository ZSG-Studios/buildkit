/// <summary>
/// The owner's side of a Blueprint tool: the blueprint they hold (to save, show and paste), the
/// uploads waiting for the host's answer, the download coming in from the host, and the ghost that
/// previews what is held. Each tool keeps one (<see cref="BlueprintTool.Clipboard"/>).
/// What it holds always ends up matching the host: a copy holds what the host copied, and an upload
/// is held only once the host accepts it.
/// </summary>
public sealed class BlueprintClipboard
{
	readonly Dictionary<int, BlueprintData> pending = new();
	readonly BlueprintAssembler download = new();
	readonly BlueprintGhost ghost = new();
	BlueprintData data;
	Connection previewOwner;
	int lastUpload;

	/// <summary>
	/// The blueprint held, or null.
	/// </summary>
	public BlueprintData Data => data;

	/// <summary>
	/// The download in progress, if any.
	/// </summary>
	public BlueprintAssembler Download => download;

	/// <summary>
	/// The paste preview of <see cref="Data"/>.
	/// </summary>
	public BlueprintGhost Ghost => ghost;

	/// <summary>Only the local connection that received the clipboard may preview it.</summary>
	public bool CanPreview( Connection owner ) => data is not null && owner is not null &&
		owner == previewOwner && owner == Connection.Local;

	/// <summary>
	/// How many uploads are waiting for the host's answer.
	/// </summary>
	public int PendingCount => pending.Count;

	/// <summary>
	/// Holds <paramref name="blueprint"/> (null to hold nothing) and previews it. Uploads still waiting
	/// for the host are left alone: an answer that comes later is newer than this.
	/// </summary>
	public void Hold( BlueprintData blueprint )
	{
		data = blueprint;
		previewOwner = blueprint is null ? null : Connection.Local;
		ghost.Load( blueprint );
	}

	/// <summary>
	/// Drops the held clip, partial download and pending uploads so late continuations cannot restore them.
	/// </summary>
	public void Clear()
	{
		pending.Clear();
		download.Reset();
		Hold( null );
	}

	/// <summary>
	/// Starts waiting for the host's answer to an upload of <paramref name="blueprint"/>. Returns the
	/// upload's id, which goes to the host with the upload and comes back with its answer.
	/// </summary>
	public int BeginUpload( BlueprintData blueprint )
	{
		lastUpload++;
		pending[lastUpload] = blueprint;
		return lastUpload;
	}

	/// <summary>
	/// The host answered upload <paramref name="id"/>: holds it when <paramref name="accepted"/>,
	/// otherwise keeps what was held, which is what the host still has too. The host answers uploads
	/// in the order they were sent, so older uploads still waiting are dropped. Returns false, changing
	/// nothing, for an id that isn't waiting (already answered, cleared, or never sent).
	/// </summary>
	public bool Settle( int id, bool accepted )
	{
		if ( !pending.TryGetValue( id, out var blueprint ) ) return false;

		foreach ( var older in pending.Keys.Where( x => x <= id ).ToList() )
			pending.Remove( older );

		if ( accepted ) Hold( blueprint );
		return true;
	}

	/// <summary>
	/// Takes chunk <paramref name="index"/> of <paramref name="count"/> of a download of
	/// <paramref name="length"/> characters, and holds the blueprint once it's whole. Every chunk but the
	/// last is full, so the first one says the host's chunk size. Returns null, or a refusal reason code.
	/// </summary>
	public string Receive( int index, int count, int length, string chunk, int maxChars )
	{
		if ( index == 0 )
		{
			var reason = download.Begin( length, count, maxChars, chunk?.Length ?? 0 );
			if ( reason is not null ) return reason;
		}

		if ( !download.IsActive ) return null;

		var refused = download.Add( index, chunk );
		if ( refused is not null || !download.IsComplete ) return refused;

		var blueprint = BlueprintData.Read( download.Text() );
		download.Reset();
		if ( blueprint is null ) return "blueprint.refuse.bad_file";

		Hold( blueprint );
		return null;
	}
}
