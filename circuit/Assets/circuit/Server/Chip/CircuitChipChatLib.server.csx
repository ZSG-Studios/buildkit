//
// Host only. Chip library: chat.
//

/// <summary>
/// Chat functions: print(...) shows a line in the chip owner's chat and hint(Text, Seconds) a
/// notice (both limited to PrintsPerSecond, cut to MaxPrintLength); runOnChat(1) runs the main
/// body for every chat message with chatClk() true, lastSaid() and lastSpoke() telling what and
/// who; hideChat(1) during that run (or in event chat) hides the message.
/// </summary>
public static class CircuitChipChatLib
{
	/// <summary>
	/// Adds the chat functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "print", "...", "", ( r, a ) => Print( r, string.Join( " ", a.Select( x => CircuitChipValues.Text( x ) ) ) ), 2 );
		t.Fn( "hint", "sn", "", ( r, a ) => Hint( r, (string)a[0], (double)a[1] ), 2 );
		t.Fn( "runOnChat", "n", "", ( r, a ) => { r.RunOnChat = (double)a[0] != 0; return null; } );
		t.Fn( "chatClk", "", "n", ( r, a ) => CircuitChipValues.Bool( r.ChatClk ) );
		t.Fn( "lastSaid", "", "s", ( r, a ) => r.LastSaid ?? "" );
		t.Fn( "lastSpoke", "", "e", ( r, a ) => r.LastSpeaker );
		t.Fn( "hideChat", "n", "", ( r, a ) => { r.HideChat = (double)a[0] != 0; return null; } );
	}

	static object Print( CircuitChipRuntime runtime, string text )
	{
		text = CircuitChipCoreLib.Cut( text, runtime.Policy.MaxPrintLength );
		if ( !runtime.Prints.Take() ) return null;

		runtime.Remember( text );
		var owner = runtime.Owner;
		if ( owner is not null ) runtime.Chip.PrintTo( owner, text );
		return null;
	}

	static object Hint( CircuitChipRuntime runtime, string text, double seconds )
	{
		text = CircuitChipCoreLib.Cut( text, runtime.Policy.MaxPrintLength );
		if ( !runtime.Prints.Take() ) return null;

		runtime.Remember( text );
		var owner = runtime.Owner;
		var time = double.IsFinite( seconds ) ? (float)Math.Clamp( seconds, 0.5, 10 ) : 3f;
		if ( owner is not null ) Notices.SendNotice( owner, "memory", CircuitLook.Accent, text, time );
		return null;
	}
}
