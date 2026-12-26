//
// Host only. A Constant somebody wires into a PIN turns secret.
//

/// <summary>
/// Run by the wiring a player does, never by a load or a paste, so old builds are left as they are.
/// </summary>
public static class CircuitPinSecret
{
	/// <summary>
	/// After <paramref name="wire"/> was made into <paramref name="target"/>. Returns the Constant it
	/// turned secret, for the undo to open again, or null.
	/// </summary>
	public static CircuitConstant Wired( Connection caller, CircuitComponent target, CircuitWire wire )
	{
		if ( wire?.Source is not CircuitConstant constant || !constant.IsValid() || !CircuitSecrets.IsPin( target, wire.Input ) ) return null;

		constant.PinFeeds.RemoveAll( x => !Live( x.Target, x.Wire ) );
		constant.PinFeeds.Add( new CircuitPinFeed { Target = target, Wire = wire } );

		var readable = !constant.Secret && (constant.Value != 0 || constant.Message.Length > 0);
		if ( !constant.MakeSecret() ) return null;

		constant.GameObject.Network?.Refresh();
		if ( (constant.Owner ?? caller) is { } owner )
			Notices.SendLocalizedNotice( owner, "lock", CircuitLook.Accent,
				readable ? "#circuit.notice.pin_secret_readable" : "#circuit.notice.pin_secret",
				// Sandbox's notice RPC fails to read null tokens, so always send a dictionary.
				new Dictionary<string, string>(), 8 );
		return constant;
	}

	/// <summary>After the undo took that wire off. Stays secret while the Constant still sets another PIN.</summary>
	public static void Unwired( CircuitConstant constant )
	{
		if ( !constant.IsValid() ) return;
		constant.PinFeeds.RemoveAll( x => !Live( x.Target, x.Wire ) );
		if ( constant.PinFeeds.Count > 0 ) return;

		constant.Reopen();
		constant.GameObject.Network?.Refresh();
	}

	static bool Live( CircuitComponent target, CircuitWire wire ) => target.IsValid() && target.Wires.Contains( wire );
}
