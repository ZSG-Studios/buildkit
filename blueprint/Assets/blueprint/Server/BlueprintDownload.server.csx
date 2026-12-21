//
// Host only. A copy on its way back to its player: the host sends it chunk by chunk, paced by
// BlueprintPasteDriver under the per-player and server-wide transfer rates.
//

/// <summary>
/// One player's queued copy download.
/// </summary>
public sealed class BlueprintDownload
{
	string text;
	int itemRevision;
	int generation;
	int chunkChars;
	int next;
	int count;
	System.Func<BlueprintChunk, bool> send;

	/// <summary>
	/// The player's own rate, refilled at <see cref="BlueprintPolicy.TransferCharsPerSecond"/>.
	/// </summary>
	public BlueprintRate Rate { get; set; } = new();

	/// <summary>
	/// True while chunks are still waiting to go.
	/// </summary>
	public bool IsActive => text is not null && next < count;

	/// <summary>
	/// How many chunks have gone so far.
	/// </summary>
	public int Sent => next;

	/// <summary>
	/// How many chunks the download takes.
	/// </summary>
	public int Count => count;

	/// <summary>
	/// The length of the next chunk to go, or 0 when none waits.
	/// </summary>
	public int NextLength => IsActive ? Math.Min( chunkChars, text.Length - next * chunkChars ) : 0;

	/// <summary>
	/// Queues <paramref name="blueprint"/> in chunks of <paramref name="size"/> characters, sent with
	/// <paramref name="sender"/>, replacing a download still queued. Chunks are cut as they go, so a
	/// queued download holds only the text itself.
	/// </summary>
	public void Start( string blueprint, int size, System.Func<BlueprintChunk, bool> sender )
	{
		Reset();
		if ( string.IsNullOrEmpty( blueprint ) || size <= 0 || sender is null ) return;

		itemRevision = BlueprintGameItems.Revision();
		text = blueprint;
		chunkChars = size;
		count = BlueprintChunks.Count( blueprint.Length, size );
		send = sender;
	}

	/// <summary>
	/// Sends the next chunk. Returns its length, or 0 when nothing went; a sender that can no longer
	/// deliver ends the download.
	/// </summary>
	public int SendNext()
	{
		if ( !IsActive ) return 0;
		// Production downloads start with the authorized published clip. Recheck if
		// the game tightens its exclusions while the remaining chunks are queued.
		if ( itemRevision != BlueprintGameItems.Revision() )
		{
			var data = BlueprintData.Read( text );
			if ( data is null || !BlueprintCircuitFormat.Allowed( data.Objects ) )
			{
				Reset();
				return 0;
			}
			itemRevision = BlueprintGameItems.Revision();
		}

		var length = NextLength;
		var chunk = new BlueprintChunk
		{
			Index = next,
			Count = count,
			Length = text.Length,
			Text = text.Substring( next * chunkChars, length )
		};

		var current = generation;
		next++;
		var delivered = false;
		try
		{
			delivered = send( chunk );
		}
		catch ( Exception )
		{
			delivered = false;
		}

		// The sender may have cleared this transfer or started a replacement.
		if ( current != generation ) return delivered ? length : 0;
		if ( !delivered )
		{
			Reset();
			return 0;
		}

		if ( next >= count ) Finish();
		return length;
	}

	void Finish()
	{
		text = null;
		send = null;
	}

	/// <summary>
	/// Drops the download.
	/// </summary>
	public void Reset()
	{
		generation++;
		Finish();
		next = 0;
		count = 0;
	}
}
