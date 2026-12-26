/// <summary>
/// The kinds that outputs taking any value carry now, as one short synced text: "Out=2 Nearest=5", with the
/// number of the <see cref="CircuitType"/>. An output that is not listed has no value yet.
/// </summary>
public static class CircuitOutputKinds
{
	/// <summary>Whether any output of <paramref name="part"/> takes any value.</summary>
	public static bool Open( CircuitComponent part )
	{
		foreach ( var port in part.Ports.Outputs )
			if ( port.Any ) return true;
		return false;
	}

	/// <summary>
	/// The text for what <paramref name="part"/> carries now. Host only. Number 0 is also what an empty output
	/// reads, so it is listed only for a part with wires, or for an output that is in <paramref name="known"/>.
	/// Nothing is listed for a part that a secret Constant is wired into.
	/// </summary>
	public static string Write( CircuitComponent part, string known )
	{
		foreach ( var wire in part.Wires )
			if ( wire?.Source is CircuitConstant constant && constant.Secret ) return "";

		// Radio and Data Connector outputs get their values without a wire on this part.
		var wired = part.Wires.Count > 0 && part is not CircuitWirelessRadio && part is not CircuitDataPlug;
		var text = "";
		foreach ( var port in part.Ports.Outputs )
		{
			if ( !port.Any || port.Value is null ) continue;
			if ( Empty( port, wired, known ) ) continue;
			if ( text.Length > 0 ) text += " ";
			text += port.Id + "=" + ((int)port.Value.Type).ToString();
		}
		return text;
	}

	static bool Empty( CircuitPort port, bool wired, string known ) =>
		!wired && port.Value.Type == CircuitType.Number && port.Value.Number == 0 && Find( known, port.Id ) < 0;

	/// <summary>Whether <paramref name="known"/> is what <see cref="Write"/> gives now. Allocates nothing, so the
	/// host's sweep can ask it for every part.</summary>
	public static bool Current( CircuitComponent part, string known )
	{
		known ??= "";
		var wires = part.Wires;
		for ( var i = 0; i < wires.Count; i++ )
			if ( wires[i]?.Source is CircuitConstant constant && constant.Secret ) return known.Length == 0;

		var wired = wires.Count > 0 && part is not CircuitWirelessRadio && part is not CircuitDataPlug;
		var outputs = part.Ports.Outputs;
		var at = 0;
		for ( var i = 0; i < outputs.Count; i++ )
		{
			var port = outputs[i];
			if ( !port.Any || port.Value is null || Empty( port, wired, known ) ) continue;
			if ( at > 0 )
			{
				if ( at >= known.Length || known[at] != ' ' ) return false;
				at++;
			}
			var id = port.Id;
			if ( known.Length < at + id.Length + 2 || string.CompareOrdinal( known, at, id, 0, id.Length ) != 0 ) return false;
			if ( known[at + id.Length] != '=' || known[at + id.Length + 1] - '0' != (int)port.Value.Type ) return false;
			at += id.Length + 2;
		}
		return at == known.Length;
	}

	/// <summary>The number of the kind listed for <paramref name="output"/>, or -1.</summary>
	public static int Find( string text, string output )
	{
		if ( string.IsNullOrEmpty( text ) || string.IsNullOrEmpty( output ) ) return -1;
		var at = 0;
		while ( at < text.Length )
		{
			var end = text.IndexOf( ' ', at );
			if ( end < 0 ) end = text.Length;
			if ( end - at == output.Length + 2 && text[at + output.Length] == '=' &&
				string.Compare( text, at, output, 0, output.Length, StringComparison.OrdinalIgnoreCase ) == 0 )
			{
				var kind = text[end - 1] - '0';
				return kind >= 0 && kind <= (int)CircuitType.Table ? kind : -1;
			}
			at = end + 1;
		}
		return -1;
	}
}
