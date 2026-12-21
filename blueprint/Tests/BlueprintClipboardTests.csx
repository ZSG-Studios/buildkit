/// <summary>
/// The owner's clipboard pairs each host answer with the upload it answers: an upload is held only
/// when the host accepts that very upload, a late answer to an older upload holds the older one (as
/// the host does), answers already given or given up on (cleared) change nothing, and a download
/// arriving between an upload and its answer doesn't drop the upload.
/// </summary>
public static class BlueprintClipboardTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var one = BlueprintData.Read( "{\"Objects\":[{\"Name\":\"one\"}]}" );
		var two = BlueprintData.Read( "{\"Objects\":[{\"Name\":\"two\"},{\"Name\":\"two\"}]}" );
		check.True( one is not null && two is not null, "the test blueprints read" );
		if ( one is null || two is null ) return check.Result();

		var clipboard = new BlueprintClipboard();
		check.True( clipboard.Data is null, "a new clipboard holds nothing" );
		check.Equal( 0, clipboard.PendingCount, "and waits for nothing" );
		check.True( clipboard.Ghost is not null && clipboard.Download is not null, "it has a ghost and a download" );

		// Two uploads in a row: the answer to the first holds the first, not the second.
		var first = clipboard.BeginUpload( one );
		var second = clipboard.BeginUpload( two );
		check.True( first != second, "every upload has its own id" );
		check.True( clipboard.Data is null, "an upload isn't held before the host answers" );
		check.Equal( 2, clipboard.PendingCount, "both wait" );

		check.True( clipboard.Settle( first, true ), "the first upload's answer settles it" );
		check.True( clipboard.Data == one, "the late answer to the first holds the first" );
		var ghost = clipboard.Ghost;
		var firstRevision = ghost.Revision;
		check.True( ghost.NeedsModels && !clipboard.CanPreview( null ), "holding data defers model parsing and requires an owner" );
		check.Equal( 1, clipboard.PendingCount, "the second still waits" );

		check.True( clipboard.Settle( second, false ), "the second upload's refusal settles it" );
		check.True( clipboard.Data == one, "a refused upload keeps what was held" );
		check.True( ghost.Revision == firstRevision && ghost.NeedsModels, "refusal preserves the pending preview" );
		check.Equal( 0, clipboard.PendingCount, "nothing waits" );

		check.True( !clipboard.Settle( second, true ), "an upload can't be answered twice" );
		check.True( !clipboard.Settle( 12345, true ), "an id never sent settles nothing" );
		check.True( clipboard.Data == one, "neither changes what is held" );

		// The newer answer arriving first: the older upload is dropped, as the host answered in order.
		var third = clipboard.BeginUpload( one );
		var fourth = clipboard.BeginUpload( two );
		check.True( clipboard.Settle( fourth, true ), "the newer answer settles" );
		check.True( clipboard.Data == two, "and holds the newer upload" );
		check.True( !ghost.Prepare( firstRevision ) && ghost.NeedsModels, "stale work cannot consume the replacement preview" );
		check.Equal( 0, clipboard.PendingCount, "older uploads stop waiting" );
		check.True( !clipboard.Settle( third, true ), "an older answer after a newer one changes nothing" );
		check.True( clipboard.Data == two, "the newer upload stays held" );

		// Clearing gives up on every upload still waiting.
		var fifth = clipboard.BeginUpload( one );
		var beforeClear = ghost.Revision;
		clipboard.Clear();
		check.True( !ghost.Prepare( beforeClear ) && !ghost.NeedsModels && !clipboard.CanPreview( Connection.Local ),
			"clear invalidates outstanding model work" );
		check.True( clipboard.Data is null, "Clear holds nothing" );
		check.Equal( 0, clipboard.PendingCount, "Clear forgets waiting uploads" );
		check.True( !clipboard.Settle( fifth, true ), "an answer after Clear settles nothing" );
		check.True( clipboard.Data is null, "so a cleared upload doesn't come back" );

		// A download while an upload waits: the download is held, and the upload's answer, which the
		// host sent after the copy, holds the upload.
		var sixth = clipboard.BeginUpload( one );
		check.Equal( null, clipboard.Receive( 0, 1, two.Text.Length, two.Text, 1_000_000 ), "a one-chunk download is taken" );
		check.True( clipboard.Data is not null && clipboard.Data.Text == two.Text, "the download is held" );
		var downloaded = ghost.Revision;
		check.True( ghost.NeedsModels, "the last chunk leaves models for a later frame" );
		check.Equal( 1, clipboard.PendingCount, "the upload still waits" );
		check.True( clipboard.Settle( sixth, true ), "its answer settles it" );
		check.True( clipboard.Data == one, "and holds the upload" );
		check.True( !ghost.Prepare( downloaded ) && !ghost.Prepare( firstRevision ) && ghost.NeedsModels,
			"neither the download nor an older hold of the same data can replace this preview" );
		var current = ghost.Revision;
		check.True( ghost.Prepare( current ) && !ghost.NeedsModels && !ghost.Prepare( current ) &&
			clipboard.Data == one, "the current preview prepares once without changing clipboard data" );

		check.True( clipboard.BeginUpload( two ) > sixth, "ids keep counting up" );

		return check.Result();
	}
}
