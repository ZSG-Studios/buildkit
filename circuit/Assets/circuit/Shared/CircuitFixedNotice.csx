using Sandbox.UI;

/// <summary>
/// Send fixed refusal codes only to the requesting player. Resolve captions on that
/// player's machine. All other reasons and parameterized notices keep the stock path.
/// </summary>
public static class CircuitFixedNotice
{
	// Wire IDs are one-based. Keep the order stable. Zero always means the native path.
	static readonly string[] Reasons = new string[]
	{
		"circuit.refuse.clearance",
		"circuit.refuse.door_busy",
		"circuit.refuse.door_fit",
		"circuit.refuse.door_same",
		"circuit.refuse.meter_range",
		"circuit.refuse.native_links",
		"circuit.refuse.paint",
		"circuit.refuse.preview_limit",
		"circuit.refuse.stale_preview",
		"circuit.refuse.model_missing"
	};

	internal static int Code( string reason, Dictionary<string, string> tokens = null )
	{
		if ( tokens is not null && tokens.Count != 0 ) return 0;
		for ( int i = 0; i < Reasons.Length; i++ )
			if ( Reasons[i] == reason ) return i + 1;
		return 0;
	}

	internal static string Reason( int code ) => code >= 1 && code <= Reasons.Length ? Reasons[code - 1] : null;

	public static void Send( Connection player, string reason, Dictionary<string, string> tokens = null )
	{
		if ( !Networking.IsHost || player is null || player.Id == Guid.Empty || string.IsNullOrEmpty( reason ) ) return;
		var code = Code( reason, tokens );
		if ( code == 0 )
		{
			CircuitRefuse.Send( player, reason, tokens );
			return;
		}

		if ( !Connection.All.Any( x => x == player && x.Id == player.Id ) ) return;
		if ( player == Connection.Local ) Show( code );
		else if ( !player.IsHost )
		{
			using ( Rpc.FilterInclude( player ) ) Receive( code );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void Receive( int code )
	{
		if ( Networking.IsHost || Connection.Local is null || Connection.Local.IsHost ) return;
		Show( code );
	}

	static void Show( int code )
	{
		var reason = Reason( code );
		if ( reason is null || Notices.Current == null || Notices.Current.Panel == null ) return;
		var text = CircuitSheetPhrase.Resolve( "#" + reason );
		if ( string.IsNullOrWhiteSpace( text ) || text == reason || text == "#" + reason ) return;
		Notices.AddNotice( "block", CircuitLook.Invalid, text, 3f );
	}
}
