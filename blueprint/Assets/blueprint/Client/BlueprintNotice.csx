using Sandbox.UI;

/// <summary>
/// A short notice on this machine only, with its text from a Blueprint phrase: the browser's results and
/// a download the owner couldn't read. Scripts can't translate text themselves (GetPhrase is unavailable
/// to them) and Sandbox's notices show their text as given, so the notice's text label is switched back
/// to treating its "#phrase" as a language token, which the engine resolves when it draws.
/// Notices from the host go through <see cref="BlueprintRefuse"/> or Notices.SendLocalizedNotice instead.
/// </summary>
public static class BlueprintNotice
{
	// The panel last shown for each phrase: the same line is not stacked while it is still up.
	static readonly Dictionary<string, NoticePanel> shown = new();

	/// <summary>
	/// Shows <paramref name="phrase"/> (a key without the leading #, such as "blueprint.refuse.missing"):
	/// a refusal for refusal keys (".refuse."), otherwise a confirmation. Returns the notice, or null
	/// when the scene has no notices or there's no phrase.
	/// </summary>
	public static NoticePanel Show( string phrase )
	{
		if ( string.IsNullOrEmpty( phrase ) ) return null;

		if ( shown.TryGetValue( phrase, out var last ) && last.IsValid() && !last.IsDeleting ) return last;

		var refused = phrase.Contains( ".refuse." );
		var notice = Notices.AddNotice( refused ? "block" : "check_circle", refused ? BlueprintLook.Invalid : BlueprintLook.Accent, "#" + phrase, 3 );
		if ( notice is null ) return null;

		foreach ( var label in notice.Descendants.OfType<Label>() )
		{
			if ( !label.HasClass( "text" ) ) continue;

			// Cleared first, so setting the same text again is seen as a change and resolved.
			label.Text = "";
			label.Tokenize = true;
			label.Text = "#" + phrase;
		}

		shown[phrase] = notice;
		return notice;
	}
}
