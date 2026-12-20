//
// Reading a component's synced wire-end list on any machine.
//

/// <summary>
/// One wire touching a component, as the client sees it in <see cref="CircuitComponent.WireEnds"/>:
/// which of the component's ports it touches, whether it arrives there or leaves, and the other
/// end (the other part's object id and its port id). The client resolves the id to a part through
/// <see cref="CircuitWireRegistry"/>.
/// </summary>
public sealed class CircuitWireEnd
{
	/// <summary>
	/// The port id on the component this end belongs to.
	/// </summary>
	public string Port { get; set; }

	/// <summary>
	/// True when a wire arrives into <see cref="Port"/> (an input), false when it leaves from it (an output).
	/// </summary>
	public bool Input { get; set; }

	/// <summary>
	/// The other part's object id text (a Guid), for the registry lookup.
	/// </summary>
	public string OtherId { get; set; }

	/// <summary>
	/// The port id at the other end.
	/// </summary>
	public string OtherPort { get; set; }
}

/// <summary>
/// Reads <see cref="CircuitComponent.WireEnds"/> — the host-synced list of every wire touching a
/// component, one item per wire, space separated:
/// <c>in:&lt;input&gt;=&lt;sourceId&gt;/&lt;output&gt;</c> for wires arriving here and
/// <c>out:&lt;output&gt;=&lt;targetId&gt;/&lt;input&gt;</c> for wires leaving. Pure string
/// work, so the wire tool's markers, its listing line and its settings pane all read the same
/// truth on the host and on a client.
/// </summary>
public static class CircuitWireEnds
{
	/// <summary>
	/// The most ends kept per direction (inputs fed here, outputs fed out), matching the
	/// per-component wire cap; past it the list says nothing more about that direction.
	/// </summary>
	public const int Max = 64;

	/// <summary>
	/// Parses the ends of one direction into <paramref name="into"/> (cleared first). Malformed
	/// items are skipped; the string is what the host made, so this is only belt and braces.
	/// </summary>
	public static void Parse( string text, bool inputs, List<CircuitWireEnd> into )
	{
		into.Clear();
		if ( string.IsNullOrEmpty( text ) ) return;

		var want = inputs ? "in:" : "out:";
		foreach ( var item in text.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
		{
			if ( !item.StartsWith( want, StringComparison.Ordinal ) ) continue;

			var rest = item.Substring( want.Length );
			var equals = rest.IndexOf( '=' );
			if ( equals <= 0 ) continue;

			var port = rest.Substring( 0, equals );
			var slash = rest.IndexOf( '/', equals + 1 );
			if ( slash < 0 ) continue;

			into.Add( new CircuitWireEnd
			{
				Port = port,
				Input = inputs,
				OtherId = rest.Substring( equals + 1, slash - equals - 1 ),
				OtherPort = rest.Substring( slash + 1 )
			} );
		}
	}

	/// <summary>
	/// Whether any wire touches <paramref name="portId"/>, in either direction.
	/// </summary>
	public static bool Wired( string text, string portId )
	{
		if ( string.IsNullOrEmpty( text ) || string.IsNullOrEmpty( portId ) ) return false;

		foreach ( var item in text.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var colon = item.IndexOf( ':' );
			var equals = item.IndexOf( '=' );
			if ( colon < 0 || equals <= colon ) continue;

			var port = item.Substring( colon + 1, equals - colon - 1 );
			if ( string.Equals( port, portId, StringComparison.OrdinalIgnoreCase ) ) return true;
		}

		return false;
	}
}
