namespace Buildkit.Extender;

/// <summary>
/// Something a viewer did in the player's own stream chat. Raised only on the streaming player's machine, and only
/// while they have turned extender_stream_events on. Viewer names and text are strangers' input.
/// </summary>
public sealed class StreamEvent : ExtenderEvent
{
	internal StreamEvent( string kind, string user, string text, int amount )
	{
		Kind = kind;
		User = user;
		Text = text;
		Amount = amount;
	}

	/// <summary>"message", "subscribe" or "raid".</summary>
	public string Kind { get; }
	public string User { get; }
	public string Text { get; }

	/// <summary>Bits for a message, months for a subscription, viewers for a raid.</summary>
	public int Amount { get; }
}
