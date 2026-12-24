namespace Buildkit.Extender;

public static partial class Addons
{
	/// <summary>
	/// Drop an addon's event handlers, object grants, chat commands, HUD cards, console commands, jobs, listening and mixers. Call it first
	/// thing when your addon starts, so nothing from before a hotload stays behind. Deny rules are left alone, because
	/// this takes any addon's name: give <see cref="Rules.Deny"/> an owner or keep its handle. Chat commands added
	/// with an owner are left alone for the same reason.
	/// </summary>
	public static void Release( string addon )
	{
		Events.Off( addon );
		ObjectAccess.Off( addon );
		ChatCommands.Off( addon );
		Jobs.Cancel( addon );
		VoiceToText.Cancel( addon );
		Mixers.Off( addon );
		ReleaseScreen( addon );
	}

	// What needs the screen lives in Bridge/, which the offline tests leave out.
	static partial void ReleaseScreen( string addon );
}
