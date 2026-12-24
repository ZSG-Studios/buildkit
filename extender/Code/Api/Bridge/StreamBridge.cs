using Sandbox;

namespace Buildkit.Extender;

internal static class ExtenderStreamSettings
{
	/// <summary>
	/// Off until the streaming player turns it on. Protected, and on a static class, so no script or game code
	/// can switch it on.
	/// </summary>
	[ConVar( "extender_stream_events", ConVarFlags.Saved | ConVarFlags.Protected )]
	internal static bool Enabled { get; set; }
}

internal sealed class ExtenderStreamBridge : GameObjectSystem<ExtenderStreamBridge>, Streamer.IEvents
{
	public ExtenderStreamBridge( Scene scene ) : base( scene ) { }

	void Streamer.IEvents.OnStreamMessage( Streamer.ChatMessage message ) =>
		Raise( "message", message.Viewer?.DisplayName, message.Message, message.Bits );

	void Streamer.IEvents.OnStreamSubscribe( Streamer.SubscribeMessage message ) =>
		Raise( "subscribe", message.Viewer?.DisplayName, message.Message, message.CumulativeMonths );

	void Streamer.IEvents.OnStreamRaid( Streamer.RaidMessage message ) =>
		Raise( "raid", message.RaiderDisplayName, null, message.ViewerCount );

	private void Raise( string kind, string user, string text, int amount )
	{
		if ( HostOptions.StreamEvents && ExtenderStreamSettings.Enabled ) Events.Hub.Raise( new StreamEvent( kind, user, text, amount ) );
	}
}
