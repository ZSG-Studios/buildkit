namespace Buildkit.Extender;

public static partial class Addons
{
	static partial void ReleaseScreen( string addon )
	{
		HudCards.Off( addon );
		Media.Off( addon );
		ConsoleCommands.Off( addon );
		HostLobby.Off( addon );
		MenuPages.Off( addon );
	}
}
