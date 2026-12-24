namespace Buildkit.Extender;

/// <summary>The checks before the host sends an addon's text to players.</summary>
internal sealed class HostSend
{
	internal static readonly HostSend Gate = new();

	internal HostSend() { }

	/// <summary>The text to send, cut to length, or null when this machine may not send it.</summary>
	internal string Allow( string operation, string addon, string text, int maxLength, int perMinute )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !ServiceGuard.IsHost() || string.IsNullOrWhiteSpace( text ) ) return null;
		if ( !ServiceGuard.Limits.Take( operation, addon, perMinute, perMinute * 4 ) ) return null;

		return text.Length > maxLength ? text.Substring( 0, maxLength ) : text;
	}
}
