/// <summary>
/// Transfer chunking cuts text into full pieces plus a shorter last one, and joins back exactly.
/// </summary>
public static class BlueprintChunksTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();

		check.Equal( 0, BlueprintChunks.Split( "", 4 ).Count, "empty text has no chunks" );
		check.Equal( 0, BlueprintChunks.Split( null, 4 ).Count, "null text has no chunks" );
		check.Equal( 0, BlueprintChunks.Split( "abc", 0 ).Count, "a zero chunk size gives no chunks" );

		var chunks = BlueprintChunks.Split( "abcdefghij", 4 );
		check.Equal( 3, chunks.Count, "ten characters in fours is three chunks" );
		check.Equal( "abcd", chunks[0], "the first chunk is full" );
		check.Equal( "efgh", chunks[1], "the second chunk is full" );
		check.Equal( "ij", chunks[2], "the last chunk holds the rest" );
		check.Equal( "abcdefghij", string.Concat( chunks ), "the chunks join back" );

		check.Equal( 1, BlueprintChunks.Split( "abcd", 4 ).Count, "text of exactly one chunk is one chunk" );
		check.Equal( 3, BlueprintChunks.Count( 10, 4 ), "Count agrees with Split" );
		check.Equal( 1, BlueprintChunks.Count( 4, 4 ), "an exact fit is one chunk" );
		check.Equal( 0, BlueprintChunks.Count( 0, 4 ), "nothing is no chunks" );
		check.Equal( 0, BlueprintChunks.Count( 10, 0 ), "a zero size is no chunks" );

		return check.Result();
	}
}
