using Buildkit.Extender;

public static class Announcer
{
	public const float Cooldown = 10f;

	private static readonly Dictionary<System.Guid, float> last = new Dictionary<System.Guid, float>();

	public static void Say( Connection caller, string[] words )
	{
		var text = string.Join( " ", words );
		if ( string.IsNullOrWhiteSpace( text ) ) return;

		// Other addons may refuse, with a reason. Rules can only take permission away.
		var reason = Rules.Check( "announcer.say", caller, text );
		if ( reason != null )
		{
			HostNotices.Send( "announcer", caller, reason );
			return;
		}

		// The Extender limits the whole addon; this keeps one player from using all of it.
		if ( last.TryGetValue( caller.Id, out var at ) && RealTime.Now - at < Cooldown ) return;
		last[caller.Id] = RealTime.Now;

		HostNotices.SendAll( "announcer", $"{caller.DisplayName}: {text}" );

		// Heard from where the speaker stands.
		var player = Player.FindForConnection( caller );
		if ( player.IsValid() ) TextToSpeech.Say( "announcer", text, player.WorldPosition );
	}

	public static string LinkRule( RuleRequest request )
	{
		var text = request.Target as string;
		if ( text is null || !text.Contains( "http" ) ) return null;
		return request.Player != null && request.Player.IsHost ? null : "Only the host may announce links.";
	}
}
