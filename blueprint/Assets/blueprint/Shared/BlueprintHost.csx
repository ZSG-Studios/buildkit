/// <summary>
/// The host side of Blueprint, as hooks. The tool is shared, but the work and the rules run only on
/// the host, in Server/BlueprintServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class BlueprintHostHooks
{
	/// <summary>
	/// Copies the requested selection into the caller's host-side blueprint. The result's Text is the
	/// blueprint JSON to send back to the player, Count the root objects copied.
	/// </summary>
	public System.Func<BlueprintCopyRequest, BlueprintResult> Copy { get; set; }

	/// <summary>
	/// Starts an upload from the caller: (caller, total characters, chunk count).
	/// </summary>
	public System.Func<Connection, int, int, BlueprintResult> UploadBegin { get; set; }

	/// <summary>
	/// Adds one upload chunk: (caller, index, text). Done once the last chunk is in and the blueprint
	/// became the caller's, with Count its root objects.
	/// </summary>
	public System.Func<Connection, int, string, BlueprintResult> UploadChunk { get; set; }

	/// <summary>
	/// Starts a queued paste of the caller's blueprint. Total is how many root objects it will create.
	/// </summary>
	public System.Func<BlueprintPasteRequest, BlueprintResult> Paste { get; set; }

	/// <summary>
	/// The caller's running paste: Count roots in so far of Total, Done when there is none running.
	/// </summary>
	public System.Func<Connection, BlueprintResult> Progress { get; set; }

	/// <summary>
	/// Forgets the caller's blueprint and drops their upload, if any.
	/// </summary>
	public System.Func<Connection, BlueprintResult> Clear { get; set; }
}

/// <summary>
/// Where shared code reaches the host side of Blueprint.
/// </summary>
public static class BlueprintHost
{
	static readonly BlueprintHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/BlueprintServerHost.server.csx, unset on clients.
	/// </summary>
	public static BlueprintHostHooks Hooks() => hooks;
}
