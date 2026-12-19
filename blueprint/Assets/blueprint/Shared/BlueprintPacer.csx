/// <summary>
/// The owner's side of an upload: cuts the blueprint into chunks as they go and paces them at the
/// host's transfer rate (<see cref="BlueprintTool.TransferRate"/>), so the host never has to refuse an
/// honest upload as too fast. It may burst one second of the rate at the start, then keeps to nine
/// tenths of it; the host allows a burst of two seconds.
/// </summary>
public sealed class BlueprintPacer
{
	/// <summary>
	/// The share of the host's rate the owner keeps to after the first burst.
	/// </summary>
	public const double Margin = 0.9;

	string text;
	int size;
	int next;
	int count;
	double rate;
	double allowance;

	/// <summary>
	/// The upload id the chunks belong to.
	/// </summary>
	public int Id { get; set; }

	/// <summary>
	/// True while chunks are still waiting to go.
	/// </summary>
	public bool IsActive => text is not null && next < count;

	/// <summary>
	/// How many chunks have gone.
	/// </summary>
	public int Sent => next;

	/// <summary>
	/// How many chunks the upload takes.
	/// </summary>
	public int Count => count;

	/// <summary>
	/// Starts pacing upload <paramref name="id"/> of <paramref name="blueprint"/> in chunks of
	/// <paramref name="chunkChars"/> at <paramref name="charsPerSecond"/> (0 or less sends everything at
	/// once), replacing an upload still going.
	/// </summary>
	public void Start( int id, string blueprint, int chunkChars, double charsPerSecond )
	{
		Stop();
		if ( string.IsNullOrEmpty( blueprint ) || chunkChars <= 0 ) return;

		Id = id;
		text = blueprint;
		size = chunkChars;
		count = BlueprintChunks.Count( blueprint.Length, chunkChars );
		rate = charsPerSecond;
		allowance = Math.Max( rate, size );
	}

	/// <summary>
	/// Drops the upload: nothing more goes.
	/// </summary>
	public void Stop()
	{
		text = null;
		next = 0;
		count = 0;
		allowance = 0;
	}

	/// <summary>
	/// Adds <paramref name="seconds"/> of allowance and returns the chunks that may go now, in order.
	/// </summary>
	public List<BlueprintChunk> Take( double seconds )
	{
		var chunks = new List<BlueprintChunk>();
		if ( !IsActive ) return chunks;

		var unlimited = rate <= 0;
		if ( !unlimited ) allowance = Math.Min( Math.Max( rate, size ), allowance + Math.Max( 0.0, seconds ) * rate * Margin );

		while ( IsActive )
		{
			var length = Math.Min( size, text.Length - next * size );
			if ( !unlimited && allowance < length ) break;

			if ( !unlimited ) allowance -= length;
			chunks.Add( new BlueprintChunk { Index = next, Count = count, Length = text.Length, Text = text.Substring( next * size, length ) } );
			next++;
		}

		if ( !IsActive ) text = null;
		return chunks;
	}
}
