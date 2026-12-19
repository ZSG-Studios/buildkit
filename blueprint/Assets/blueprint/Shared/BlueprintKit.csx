//
// Generated from shared/Kit.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Every Buildkit addon carries its own copy with its own prefix, so the addons never depend on
// each other but still look and behave the same.
//

using Sandbox.UI;

/// <summary>
/// The shared Buildkit look for Blueprint: the colours every tool uses for its ghosts and
/// selections. The crosshair is Sandbox's own, which turns red when IsValidState is false.
/// (Scripts can't use Painter, so they can't draw their own HUD.)
/// </summary>
public static class BlueprintLook
{
	/// <summary>
	/// The crosshair and outline colour when the action under the crosshair would work.
	/// </summary>
	public static readonly Color Valid = Color.White;

	/// <summary>
	/// The crosshair, ghost and outline colour when the action would be refused.
	/// </summary>
	public static readonly Color Invalid = "#e53";

	/// <summary>
	/// Selected objects, chosen points and active wires.
	/// </summary>
	public static readonly Color Accent = "#3fa9f5";

	/// <summary>
	/// The tint of a placement preview that would work.
	/// </summary>
	public static readonly Color GhostValid = Color.White.WithAlpha( 0.35f );

	/// <summary>
	/// The tint of a placement preview that would be refused.
	/// </summary>
	public static readonly Color GhostInvalid = Invalid.WithAlpha( 0.35f );

	/// <summary>
	/// The ghost tint for a preview, by whether placing it would work.
	/// </summary>
	public static Color Ghost( bool valid ) => valid ? GhostValid : GhostInvalid;
}

/// <summary>
/// Tells a player, in one short line, why the host refused their Blueprint action.
/// Host only. The phrase is a reason code from BlueprintRefusals.
/// </summary>
public static class BlueprintRefuse
{
	/// <summary>
	/// Sends the refusal line for <paramref name="reason"/> to <paramref name="player"/>.
	/// </summary>
	public static void Send( Connection player, string reason, Dictionary<string, string> tokens = null )
	{
		if ( player is null || string.IsNullOrEmpty( reason ) ) return;

		// Sandbox's notice RPC fails to read null tokens (Json.Deserialize( null ) throws), so
		// always send a dictionary.
		Notices.SendLocalizedNotice( player, "block", BlueprintLook.Invalid, "#" + reason, tokens ?? new Dictionary<string, string>(), 3 );
	}
}
