/// <summary>
/// The transfer assembler accepts a whole transfer in any order and refuses anything that breaks the
/// limits: too big, wrong chunk count, repeated, out of range, wrong-sized or extra chunks.
/// </summary>
public static class BlueprintAssemblerTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var assembler = new BlueprintAssembler();

		// A good transfer, out of order
		check.Equal( null, assembler.Begin( 10, 3, 100, 4 ), "a transfer within limits starts" );
		check.True( assembler.IsActive, "it is active" );
		check.Equal( null, assembler.Add( 2, "ij" ), "the last chunk can come first" );
		check.Equal( null, assembler.Add( 0, "abcd" ), "the first chunk is accepted" );
		check.True( !assembler.IsComplete, "it isn't complete with a chunk missing" );
		check.Equal( null, assembler.Text(), "there is no text before it completes" );
		check.Near( 2f / 3f, assembler.Progress, 0.001f, "progress counts chunks" );
		check.Equal( null, assembler.Add( 1, "efgh" ), "the middle chunk is accepted" );
		check.True( assembler.IsComplete, "it completes" );
		check.Equal( "abcdefghij", assembler.Text(), "the text joins in order" );

		// Limits at the start
		check.Equal( "blueprint.refuse.too_big", assembler.Begin( 101, 26, 100, 4 ), "more than the size limit is refused" );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Begin( 10, 2, 100, 4 ), "a chunk count that can't hold the text is refused" );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Begin( 10, 4, 100, 4 ), "too many chunks for the text is refused" );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Begin( 0, 0, 100, 4 ), "an empty transfer is refused" );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Begin( -5, 1, 100, 4 ), "a negative size is refused" );
		check.True( !assembler.IsActive, "a refused start leaves nothing active" );

		// Bad chunks end the transfer
		assembler.Begin( 10, 3, 100, 4 );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 3, "ij" ), "an out of range chunk is refused" );
		check.True( !assembler.IsActive, "a bad chunk ends the transfer" );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 0, "abcd" ), "chunks after a failure are refused" );

		assembler.Begin( 10, 3, 100, 4 );
		assembler.Add( 0, "abcd" );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 0, "abcd" ), "a repeated chunk is refused" );

		assembler.Begin( 10, 3, 100, 4 );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 0, "abcde" ), "an oversized chunk is refused" );

		assembler.Begin( 10, 3, 100, 4 );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 0, "abc" ), "a short middle chunk is refused" );

		assembler.Begin( 10, 3, 100, 4 );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 2, "ijk" ), "a last chunk of the wrong size is refused" );

		assembler.Begin( 10, 3, 100, 4 );
		check.Equal( "blueprint.refuse.bad_transfer", assembler.Add( 1, null ), "a missing chunk text is refused" );

		check.Equal( "blueprint.refuse.bad_transfer", new BlueprintAssembler().Add( 0, "a" ), "a chunk with no transfer is refused" );

		assembler.Begin( 4, 1, 100, 4 );
		assembler.Reset();
		check.True( !assembler.IsActive && !assembler.IsComplete, "Reset drops the transfer" );

		return check.Result();
	}
}
