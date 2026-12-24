/// <summary>
/// The host side of Blueprint is plugged in, and every hook refuses a missing caller.
/// </summary>
public static class BlueprintHostTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var hooks = BlueprintHost.Hooks();

		check.True( hooks.Host is not null, "the host side is set on the host" );
		if ( check.Result().Length > 0 ) return check.Result();

		const string unavailable = "blueprint.refuse.unavailable";
		check.Equal( unavailable, hooks.Copy( new BlueprintSelection() ).Reason, "a copy with no caller is refused" );
		check.Equal( unavailable, hooks.UploadBegin( null, 10, 1 ).Reason, "an upload with no caller is refused" );
		check.Equal( unavailable, hooks.UploadChunk( null, 0, "x" ).Reason, "a chunk with no caller is refused" );
		check.Equal( unavailable, hooks.Paste( new BlueprintPasteRequest() ).Reason, "a paste with no caller is refused" );
		check.Equal( unavailable, hooks.Clear( null ).Reason, "a clear with no caller is refused" );
		check.True( hooks.Progress( null ).Done, "no caller has no paste running" );

		return check.Result();
	}
}
