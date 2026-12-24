namespace Buildkit.Extender;

/// <summary>
/// For a game that compiles the Extender's source into itself: switch off what it does not want players to see or to
/// have acting by itself. Set them in code at startup. Internal, so the game's own code reaches them and addon scripts
/// cannot. All on by default, which is the Extender as it is.
///
/// Partial: a part adds its switch beside its own code or here, on by default, and checks it where it acts.
/// </summary>
internal static partial class HostOptions
{
	/// <summary>Addon HUD cards.</summary>
	internal static bool HudCards { get; set; } = true;

	/// <summary>Notices the Extender puts on screen: addons' own, and why a rule refused something.</summary>
	internal static bool Notices { get; set; } = true;

	/// <summary>Addon pages in the spawn, tool and Utilities menus (MenuPages). Script tab classes are Sandbox's.</summary>
	internal static bool MenuPages { get; set; } = true;

	/// <summary>Addons' "!name" chat commands.</summary>
	internal static bool ChatCommands { get; set; } = true;

	/// <summary>Spawn filter rules: hiding menu entries and refusing spawns and tools.</summary>
	internal static bool SpawnFilter { get; set; } = true;

	/// <summary>Circuit's voice adapter, its permission prompt and its "how to allow voice" notice.</summary>
	internal static bool VoiceAdapter { get; set; } = true;

	/// <summary>
	/// The "Listening for ..." line. Off, addons that the player allowed still listen: the game must then show for itself
	/// that the microphone is on.
	/// </summary>
	internal static bool ListeningText { get; set; } = true;

	/// <summary>
	/// The game's own drawing of Circuit's voice permission prompt, in place of its built-in one: the request's id, the
	/// device's id and the command words (empty for a recording) in; 0 while waiting, 1 for a fresh click of this
	/// player's own, -1 to refuse. Set both at startup, before the first scene. When to ask, what is remembered and when
	/// listening stops stay the Extender's: the player's voice switch still gates it, the request expires, and anything
	/// else (an exception, another number, only one of the two set, a hook taken away) is no.
	/// </summary>
	internal static System.Func<System.Guid, System.Guid, string, int> VoicePromptPoll;

	/// <summary>Take down the prompt <see cref="VoicePromptPoll"/> drew for this request.</summary>
	internal static System.Action<System.Guid> VoicePromptDismiss;

	/// <summary>
	/// Only the first seated driver of a linked contraption controls it, as in Steam's Sandbox of December 2026. Off,
	/// every seated player does, as in Sandbox's master.
	/// </summary>
	internal static bool OneDriverPerContraption { get; set; }

	/// <summary>Text addons have spoken aloud.</summary>
	internal static bool Speech { get; set; } = true;

	/// <summary>The Workshop tabs also list what this game published, not only Sandbox's items.</summary>
	internal static bool OwnWorkshopItems { get; set; } = true;
}
