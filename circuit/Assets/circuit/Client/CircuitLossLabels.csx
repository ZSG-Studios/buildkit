/// <summary>Compact display text only. The original receipt remains the authority.</summary>
public static class CircuitLossLabels
{
	sealed class End
	{
		public string Id;
		public string Caption;
	}

	// Script modules cannot resolve phrase keys inside a composite string.
	// Match the English menu titles even for legacy and alternate device modes.
	static string Title( string kind )
	{
		if ( kind == "Button" ) return "Button";
		if ( kind == "PointLight" || kind == "SpotLight" ) return "Light";
		if ( kind == "Thruster" || kind == "Wheel" ) return kind;
		if ( kind == "control.door" ) return "Door";
		if ( kind == "chip" ) return "Chip";
		switch ( CircuitMenu.Family( kind ) )
		{
			case "input.button": return "Button";
			case "input.keypad": return "Keypad";
			case "input.numpad": return "Numpad";
			case "input.pod": return "Seat Controller";
			case "input.constant": return "Constant";
			case "display.camera": return "Camera";
			case "display.text_screen": return "Screen";
			case "display.lamp": return "Light";
			case "display.sound_emitter": return "Speaker";
			case "sensor.gps": return "Motion Sensor";
			case "sensor.ranger": return "Range Sensor";
			case "sensor.target_finder": return "Target Finder";
			case "physics.forcer": return "Force Beam";
			case "physics.vector_thruster": return "Vector Thruster";
			case "physics.hoverball": return "Hoverball";
			case "physics.hydraulic": return "Hydraulic Controller";
			case "physics.weight": return "Adjustable Weight";
			case "physics.latch": return "Weld Latch";
			case "physics.servo": return "Servo";
			case "physics.magnet": return "Magnet";
			case "comms.radio": return "Radio";
			case "comms.plug": return "Data Connector";
		}
		var name = CircuitLooks.Metadata( kind )?.Name;
		if ( string.IsNullOrEmpty( name ) ) return null;
		if ( kind == "gate.and" || kind == "gate.or" || kind == "gate.not" || kind == "gate.xor" ||
			kind == "gate.nand" || kind == "gate.nor" || kind == "gate.xnor" ) return name.ToUpperInvariant();
		return name;
	}

	static End Parse( string text )
	{
		var split = text.IndexOf( " [", StringComparison.Ordinal );
		if ( split < 1 ) return null;
		var close = split + 2 + 36;
		if ( text.Length <= close + 2 || text[close] != ']' || text[close + 1] != '.' ) return null;
		var raw = text.Substring( split + 2, 36 );
		if ( !Guid.TryParse( raw, out var guid ) ||
			!string.Equals( raw, guid.ToString(), StringComparison.OrdinalIgnoreCase ) ) return null;
		var port = text.Substring( close + 2 );
		if ( port.Length > 64 ) return null;
		foreach ( var c in port )
			if ( !char.IsLetterOrDigit( c ) && c != '_' ) return null;
		var name = Title( text.Substring( 0, split ) );
		if ( name is null ) return null;
		return new End { Id = guid.ToString( "N" ), Caption = name + "." + port };
	}

	// Count distinct identities, not occurrences. At most six bounded passes
	// even when IDs differ only in their last digit.
	static Dictionary<string, string> Prefixes( HashSet<string> ids )
	{
		var result = new Dictionary<string, string>();
		for ( var width = 8; width < 32 && result.Count < ids.Count; width += 4 )
		{
			var seen = new HashSet<string>();
			var collisions = new HashSet<string>();
			foreach ( var id in ids )
			{
				if ( result.ContainsKey( id ) ) continue;
				var prefix = id.Substring( 0, width );
				if ( !seen.Add( prefix ) ) collisions.Add( prefix );
			}
			foreach ( var id in ids )
			{
				if ( result.ContainsKey( id ) ) continue;
				var prefix = id.Substring( 0, width );
				if ( !collisions.Contains( prefix ) ) result[id] = prefix;
			}
		}
		foreach ( var id in ids )
			if ( !result.ContainsKey( id ) ) result[id] = id;
		return result;
	}

	public static List<string> Format( string receipt )
	{
		var labels = new List<string>();
		if ( string.IsNullOrEmpty( receipt ) ) return labels;
		var lines = receipt.Split( '\n' );
		var sources = new End[lines.Length];
		var targets = new End[lines.Length];
		var ids = new HashSet<string>();
		for ( var i = 0; i < lines.Length; i++ )
		{
			var line = lines[i];
			labels.Add( line );
			var start = line.StartsWith( "* ", StringComparison.Ordinal ) ? 2 : 0;
			var arrow = line.IndexOf( " → ", StringComparison.Ordinal );
			if ( arrow <= start ) continue;
			var source = Parse( line.Substring( start, arrow - start ) );
			var target = Parse( line.Substring( arrow + 3 ) );
			if ( source is null || target is null ) continue;
			sources[i] = source;
			targets[i] = target;
			ids.Add( source.Id );
			ids.Add( target.Id );
		}
		var shortIds = Prefixes( ids );
		for ( var i = 0; i < lines.Length; i++ )
		{
			var source = sources[i];
			var target = targets[i];
			if ( source is null ) continue;
			var mark = lines[i].StartsWith( "* ", StringComparison.Ordinal ) ? "* " : "";
			labels[i] = $"{mark}{source.Caption} → {target.Caption}\n{shortIds[source.Id]} → {shortIds[target.Id]}";
		}
		return labels;
	}
}
