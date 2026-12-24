/// <summary>
/// The host side of Blueprint. The tool is shared, but the work and the rules run only on the host,
/// whose Server/BlueprintServerHost.server.csx overrides these. They are plain methods on an object,
/// not stored delegates, so a script reload keeps them: a delegate that names a script type is dropped.
/// </summary>
public class BlueprintHostApi
{
	public virtual BlueprintResult Copy( BlueprintSelection request ) => null;
	public virtual BlueprintResult UploadBegin( Connection caller, int length, int count ) => null;
	public virtual BlueprintResult UploadChunk( Connection caller, int index, string chunk ) => null;
	public virtual BlueprintResult Paste( BlueprintPasteRequest request ) => null;
	public virtual BlueprintResult Progress( Connection caller ) => null;
	public virtual BlueprintResult Clear( Connection caller ) => null;
}

/// <summary>
/// Calls into the host. Without one, as on a client, every action is refused and there is no progress.
/// </summary>
public sealed class BlueprintHostHooks
{
	const string Unavailable = "blueprint.refuse.unavailable";

	/// <summary>
	/// Set on the host, null on a client.
	/// </summary>
	public BlueprintHostApi Host { get; set; }

	/// <summary>
	/// Copies the requested selection into the caller's host-side blueprint. The result's Text is the
	/// blueprint JSON to send back to the player, Count the root objects copied.
	/// </summary>
	public BlueprintResult Copy( BlueprintSelection request ) =>
		Host is null ? BlueprintResult.Refuse( Unavailable ) : Host.Copy( request );

	/// <summary>
	/// Starts an upload from the caller: (caller, total characters, chunk count).
	/// </summary>
	public BlueprintResult UploadBegin( Connection caller, int length, int count ) =>
		Host is null ? BlueprintResult.Refuse( Unavailable ) : Host.UploadBegin( caller, length, count );

	/// <summary>
	/// Adds one upload chunk: (caller, index, text). Done once the last chunk is in and the blueprint
	/// became the caller's, with Count its root objects.
	/// </summary>
	public BlueprintResult UploadChunk( Connection caller, int index, string chunk ) =>
		Host is null ? BlueprintResult.Refuse( Unavailable ) : Host.UploadChunk( caller, index, chunk );

	/// <summary>
	/// Starts a queued paste of the caller's blueprint. Total is how many root objects it will create.
	/// </summary>
	public BlueprintResult Paste( BlueprintPasteRequest request ) =>
		Host is null ? BlueprintResult.Refuse( Unavailable ) : Host.Paste( request );

	/// <summary>
	/// The caller's running paste: Count roots in so far of Total, Done when there is none running.
	/// Null without a host.
	/// </summary>
	public BlueprintResult Progress( Connection caller ) => Host is null ? null : Host.Progress( caller );

	/// <summary>
	/// Forgets the caller's blueprint and drops their upload, if any.
	/// </summary>
	public BlueprintResult Clear( Connection caller ) =>
		Host is null ? BlueprintResult.Refuse( Unavailable ) : Host.Clear( caller );
}

/// <summary>
/// Where shared code reaches the host side of Blueprint.
/// </summary>
public static class BlueprintHost
{
	static readonly BlueprintHostHooks hooks = new();

	/// <summary>
	/// The host calls. Server/BlueprintServerHost.server.csx sets their Host.
	/// </summary>
	public static BlueprintHostHooks Hooks() => hooks;
}
