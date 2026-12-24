using System;
using Sandbox;

namespace Buildkit.Extender;

internal static partial class HostOptions
{
	/// <summary>Addons' rules on Sandbox's own actions ("sandbox.*"). The game's own rules always apply.</summary>
	internal static bool SandboxRules { get; set; } = true;

	/// <summary>Addons' object grants. The game's own always apply.</summary>
	internal static bool AddonGrants { get; set; } = true;

	/// <summary>After-events: spawned, tool used, joined, undone, cleaned up, inspector changed.</summary>
	internal static bool AfterEvents { get; set; } = true;

	/// <summary>Host, client, scene loading and collision events.</summary>
	internal static bool SceneEvents { get; set; } = true;

	/// <summary>Addons' background jobs. Off, a new job is refused.</summary>
	internal static bool Jobs { get; set; } = true;

	/// <summary>Voice to text. Off, nothing opens the microphone for it, whatever the player allowed.</summary>
	internal static bool VoiceListening { get; set; } = true;

	/// <summary>Addons' own audio mixers.</summary>
	internal static bool Mixers { get; set; } = true;

	/// <summary>Passing the player's opted-in stream messages to addons.</summary>
	internal static bool StreamEvents { get; set; } = true;
}

/// <summary>
/// For a game that compiles the Extender's source into itself: its own rules, grants and event handlers, as
/// <c>HostGame.Api.Deny( ... )</c>. All of it is internal, so addon scripts cannot reach, remove or replace it,
/// and it is asked or told before anything an addon registered. Addons.Release leaves it alone. Adding the same
/// id again replaces it, so it can be registered again after a hotload.
///
/// A game's own event types should derive from <see cref="ExtenderEvent"/>: then no script can publish a fake one.
/// </summary>
internal sealed class HostGame
{
	internal static readonly HostGame Api = new();

	internal HostGame() { }

	/// <summary>Refuse an action. Return the reason, or null to allow. A rule that throws refuses.</summary>
	internal IDisposable Deny( string id, string action, Func<RuleRequest, string> rule, int order = 0, IValid owner = null ) =>
		Rules.Book.AddGame( id, action, rule, order, owner );

	/// <summary>
	/// Let a player use an object Sandbox's prop protection refused. To stop addons granting access, refuse
	/// "sandbox.grant" with <see cref="Deny"/>; its target is the <see cref="ObjectAccessRequest"/>.
	/// </summary>
	internal IDisposable Grant( string id, Func<ObjectAccessRequest, bool> grants, IValid owner = null ) =>
		ObjectAccess.Book.AddGame( id, grants, owner );

	/// <summary>Listen for an event, ahead of every addon handler.</summary>
	internal IDisposable On<T>( string id, Action<T> handler, int order = 0, IValid owner = null ) where T : class =>
		Events.Hub.On( id, handler, order, owner, game: true );
}
