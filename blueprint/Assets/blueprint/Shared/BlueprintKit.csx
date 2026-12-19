//
// Generated from shared/Kit.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Every Buildkit addon carries its own copy with its own prefix, so the addons never depend on
// each other but still look and behave the same.
//

using Sandbox.UI;

/// <summary>
/// The shared Buildkit look for Blueprint: the colours every tool uses for its crosshair,
/// ghosts and selections, and the crosshair itself.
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

	/// <summary>
	/// Draws the Buildkit crosshair: a dot that turns red when the action would be refused.
	/// </summary>
	public static void Crosshair( Painter painter, Vector2 at, bool valid )
	{
		using var state = painter.Scope();
		painter.BlendMode = BlendMode.Normal;
		painter.Fill = valid ? Valid : Invalid;
		painter.Stroke = Stroke.Solid( valid ? Color.Black : Invalid.Darken( 0.3f ), 1f )
			.WithAlignment( Stroke.StrokeAlignment.Outside );
		painter.Circle( at, 1.5f );
	}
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

		Notices.SendLocalizedNotice( player, "block", BlueprintLook.Invalid, "#" + reason, tokens, 3 );
	}
}
