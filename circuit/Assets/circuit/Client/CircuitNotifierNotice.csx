/// <summary>
/// A Remote Notifier's notice on this machine. The text is a player's own, so it is shown as given,
/// with the sender's name when it isn't your device.
/// </summary>
public static class CircuitNotifierNotice
{
	/// <summary>Shows the notice and returns the line shown.</summary>
	public static string Show( string from, string message )
	{
		var line = string.IsNullOrEmpty( from ) ? message : $"{CircuitComponent.CleanLabel( from )}: {message}";
		Notices.AddNotice( "notifications", CircuitLook.Accent, line, 5 );
		return line;
	}
}
