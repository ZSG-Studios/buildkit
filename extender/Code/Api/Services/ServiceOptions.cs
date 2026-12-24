namespace Buildkit.Extender;

// The services' switches for a game that compiles the Extender in: see HostOptions. Off, the calls refuse or find
// nothing, and addons carry on.
internal static partial class HostOptions
{
	/// <summary>Addons' saved files (Store) and the owner's saved addon settings, which every game on a machine shares.</summary>
	internal static bool SavedData { get; set; } = true;

	/// <summary>ServerData: records in the running game's package database.</summary>
	internal static bool ServerData { get; set; } = true;

	/// <summary>Addon console commands: bk and bk_ask.</summary>
	internal static bool ConsoleCommands { get; set; } = true;

	/// <summary>Web requests, sockets and streamed audio, and Media.Refusal's answer to screens.</summary>
	internal static bool Web { get; set; } = true;

	/// <summary>Addons' saved and Workshop creations, kept and published under the running game's package.</summary>
	internal static bool Creations { get; set; } = true;

	/// <summary>Server, lobby and party listings, and opening the server browser.</summary>
	internal static bool ServerBrowser { get; set; } = true;

	/// <summary>Stats, achievements and leaderboards: all are the running game's package's own.</summary>
	internal static bool Stats { get; set; } = true;
}
