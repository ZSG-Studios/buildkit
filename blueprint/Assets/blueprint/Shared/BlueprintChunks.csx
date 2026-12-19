/// <summary>
/// Cuts blueprint JSON into transfer chunks. Uploads and downloads both send one chunk per message, and
/// <see cref="BlueprintAssembler"/> puts them back together on the other side.
/// </summary>
public static class BlueprintChunks
{
	/// <summary>
	/// <paramref name="text"/> in pieces of at most <paramref name="size"/> characters, in order.
	/// Empty text gives no chunks.
	/// </summary>
	public static List<string> Split( string text, int size )
	{
		var chunks = new List<string>();
		if ( string.IsNullOrEmpty( text ) || size <= 0 ) return chunks;

		for ( var start = 0; start < text.Length; start += size )
			chunks.Add( text.Substring( start, Math.Min( size, text.Length - start ) ) );

		return chunks;
	}

	/// <summary>
	/// How many chunks <paramref name="length"/> characters take at <paramref name="size"/> per chunk.
	/// </summary>
	public static int Count( int length, int size ) => length <= 0 || size <= 0 ? 0 : (length + size - 1) / size;
}
