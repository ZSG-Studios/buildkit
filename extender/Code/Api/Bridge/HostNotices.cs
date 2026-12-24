using Sandbox;

namespace Buildkit.Extender;

/// <summary>Sandbox's on-screen notices, sent by the host.</summary>
public static class HostNotices
{
	public const int MaxLength = 200;
	public const int PerMinute = 60;

	/// <summary>Host only. False when refused: not the host, no text, or too many this minute.</summary>
	public static bool Send( string addon, Connection player, string text, float seconds = 5f )
	{
		var send = HostSend.Gate.Allow( "notice", addon, text, MaxLength, PerMinute );
		if ( send is null || player is null ) return false;

		using ( Rpc.FilterInclude( player ) )
		{
			Show( send, seconds );
		}

		return true;
	}

	/// <summary>Host only. The same notice for every player.</summary>
	public static bool SendAll( string addon, string text, float seconds = 5f )
	{
		var send = HostSend.Gate.Allow( "notice", addon, text, MaxLength, PerMinute );
		if ( send is null ) return false;

		Show( send, seconds );
		return true;
	}

	// Each machine also limits what it accepts.
	private static readonly RateWindow _received = new( PerMinute * 2 );

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Reliable )]
	internal static void Show( string text, float seconds )
	{
		if ( !HostOptions.Notices || text is null || !_received.Take() ) return;
		if ( text.Length > MaxLength ) text = text.Substring( 0, MaxLength );

		Sandbox.UI.Notices.AddNotice( text, seconds.Clamp( 1f, 20f ) );
	}
}
