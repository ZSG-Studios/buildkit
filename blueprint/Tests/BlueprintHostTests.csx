/// <summary>
/// The host side of Blueprint is plugged in, and every hook refuses a missing caller.
/// </summary>
public static class BlueprintHostTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var hooks = BlueprintHost.Hooks();

		check.True( hooks.Copy is not null, "Copy hook is set on the host" );
		check.True( hooks.UploadBegin is not null, "UploadBegin hook is set on the host" );
		check.True( hooks.UploadChunk is not null, "UploadChunk hook is set on the host" );
		check.True( hooks.Paste is not null, "Paste hook is set on the host" );
		check.True( hooks.Progress is not null, "Progress hook is set on the host" );
		check.True( hooks.Clear is not null, "Clear hook is set on the host" );
		if ( check.Result().Length > 0 ) return check.Result();

		const string unavailable = "blueprint.refuse.unavailable";
		check.Equal( unavailable, hooks.Copy( new BlueprintCopyRequest() ).Reason, "a copy with no caller is refused" );
		check.Equal( unavailable, hooks.UploadBegin( null, 10, 1 ).Reason, "an upload with no caller is refused" );
		check.Equal( unavailable, hooks.UploadChunk( null, 0, "x" ).Reason, "a chunk with no caller is refused" );
		check.Equal( unavailable, hooks.Paste( new BlueprintPasteRequest() ).Reason, "a paste with no caller is refused" );
		check.Equal( unavailable, hooks.Clear( null ).Reason, "a clear with no caller is refused" );
		check.True( hooks.Progress( null ).Done, "no caller has no paste running" );

		return check.Result();
	}
}
