/// <summary>
/// Puts a chunked transfer back together and enforces its limits: the announced size, the chunk
/// count and size, and that every chunk arrives once. The host uses one per upload, the client one
/// per download. Every method returns null when all is well, or a refusal reason code.
/// </summary>
public sealed class BlueprintAssembler
{
	string[] parts;
	int length;
	int chunkChars;
	int received;
	int receivedChars;

	/// <summary>
	/// True once every chunk has arrived and they add up to the announced length.
	/// </summary>
	public bool IsComplete => parts is not null && received == parts.Length && receivedChars == length;

	/// <summary>
	/// True between <see cref="Begin"/> and the transfer completing or failing.
	/// </summary>
	public bool IsActive => parts is not null && !IsComplete;

	/// <summary>
	/// The share of chunks that have arrived, 0 to 1.
	/// </summary>
	public float Progress => parts is null || parts.Length == 0 ? 0f : received / (float)parts.Length;

	/// <summary>
	/// The characters this transfer will hold once whole: its announced length while one is under way, else 0.
	/// </summary>
	public int ReservedChars => parts is null ? 0 : length;

	/// <summary>
	/// Starts a transfer of <paramref name="totalChars"/> characters in <paramref name="count"/> chunks,
	/// checked against <paramref name="maxChars"/> and <paramref name="maxChunkChars"/>.
	/// </summary>
	public string Begin( int totalChars, int count, int maxChars, int maxChunkChars )
	{
		Reset();

		if ( totalChars <= 0 || count <= 0 || maxChunkChars <= 0 ) return "blueprint.refuse.bad_transfer";
		if ( totalChars > maxChars ) return "blueprint.refuse.too_big";
		if ( count != BlueprintChunks.Count( totalChars, maxChunkChars ) ) return "blueprint.refuse.bad_transfer";

		parts = new string[count];
		length = totalChars;
		chunkChars = maxChunkChars;
		return null;
	}

	/// <summary>
	/// Adds chunk <paramref name="index"/>. A bad chunk ends the transfer.
	/// </summary>
	public string Add( int index, string chunk )
	{
		if ( parts is null ) return "blueprint.refuse.bad_transfer";

		var reason = Check( index, chunk );
		if ( reason is not null )
		{
			Reset();
			return reason;
		}

		parts[index] = chunk;
		received++;
		receivedChars += chunk.Length;
		return null;
	}

	string Check( int index, string chunk )
	{
		if ( index < 0 || index >= parts.Length ) return "blueprint.refuse.bad_transfer";
		if ( parts[index] is not null ) return "blueprint.refuse.bad_transfer";
		if ( string.IsNullOrEmpty( chunk ) || chunk.Length > chunkChars ) return "blueprint.refuse.bad_transfer";
		if ( receivedChars + chunk.Length > length ) return "blueprint.refuse.bad_transfer";

		// Every chunk but the last is full, so the pieces can only fit together one way.
		var expected = index < parts.Length - 1 ? chunkChars : length - chunkChars * (parts.Length - 1);
		return chunk.Length == expected ? null : "blueprint.refuse.bad_transfer";
	}

	/// <summary>
	/// The whole text once complete, otherwise null.
	/// </summary>
	public string Text() => IsComplete ? string.Concat( parts ) : null;

	/// <summary>
	/// Drops any transfer in progress.
	/// </summary>
	public void Reset()
	{
		parts = null;
		length = 0;
		received = 0;
		receivedChars = 0;
	}
}
