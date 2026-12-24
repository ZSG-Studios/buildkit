/// <summary>
/// One name in an @inputs, @outputs or @persist list: the name and the type as written.
/// </summary>
public sealed class CircuitChipListEntry
{
	public string Name { get; set; }
	public string TypeName { get; set; } = "number";
}

/// <summary>
/// The names in one directive list, or why it can't be read.
/// </summary>
public sealed class CircuitChipList
{
	public List<CircuitChipListEntry> Entries { get; set; } = new();
	public string Error { get; set; }
}

/// <summary>
/// Reads and writes the port directives of Chip source. The compiler reads its lists through here,
/// so the editor shows the same ports the host will declare.
/// </summary>
public static class CircuitChipPortScan
{
	/// <summary>
	/// The type names a port may have, as programs write them.
	/// </summary>
	public static List<string> TypeNames() => new List<string> { "number", "bool", "string", "vector", "angle", "entity", "array", "table" };

	/// <summary>
	/// A directive's arguments: "A B:number, [X Y]:vector". Names may be separated by spaces or commas.
	/// </summary>
	public static CircuitChipList ReadList( string arguments )
	{
		var result = new CircuitChipList();
		var lexed = CircuitChipLexer.Lex( arguments ?? "" );
		if ( !lexed.Ok )
		{
			result.Error = lexed.Diagnostics[0].Message;
			return result;
		}

		var tokens = lexed.Tokens;
		var i = 0;
		while ( i < tokens.Count && tokens[i].Kind != CircuitChipTokenKind.End )
		{
			if ( tokens[i].Is( "," ) )
			{
				i++;
				continue;
			}

			var names = new List<string>();
			if ( tokens[i].Is( "[" ) )
			{
				i++;
				while ( i < tokens.Count && (tokens[i].Kind == CircuitChipTokenKind.Variable || tokens[i].Is( "," )) )
				{
					if ( !tokens[i].Is( "," ) ) names.Add( tokens[i].Text );
					i++;
				}

				if ( i >= tokens.Count || !tokens[i].Is( "]" ) || names.Count == 0 )
				{
					result.Error = "expected variable names in [ ]";
					return result;
				}

				i++;
			}
			else if ( tokens[i].Kind == CircuitChipTokenKind.Variable )
			{
				names.Add( tokens[i++].Text );
			}
			else
			{
				result.Error = $"expected a variable name (starting with a capital letter), got {tokens[i]}";
				return result;
			}

			var typeName = "number";
			if ( i < tokens.Count && tokens[i].Is( ":" ) )
			{
				i++;
				if ( i >= tokens.Count || tokens[i].Kind != CircuitChipTokenKind.Identifier )
				{
					result.Error = "expected a type after ':'";
					return result;
				}

				typeName = tokens[i++].Text;
			}

			foreach ( var name in names ) result.Entries.Add( new CircuitChipListEntry { Name = name, TypeName = typeName } );
		}

		return result;
	}

	/// <summary>
	/// The Circuit kind of a port type name, or null for one a port can't have.
	/// </summary>
	public static CircuitType? PortType( string typeName )
	{
		if ( typeName == "bool" ) return CircuitType.Bool;
		var type = CircuitChipTypes.Parse( typeName );
		if ( type is null || type == CircuitChipType.Void ) return null;
		return CircuitChipTypes.Port( type.Value );
	}

	/// <summary>
	/// The ports <paramref name="source"/> declares, in order. Lists that don't read are skipped and
	/// named in <paramref name="problems"/>; so are unknown types and repeated names.
	/// </summary>
	public static List<CircuitChipPort> Ports( string source, List<string> problems = null )
	{
		var ports = new List<CircuitChipPort>();
		foreach ( var token in CircuitChipLexer.Lex( source ?? "" ).Tokens )
		{
			if ( token.Kind != CircuitChipTokenKind.Directive || (token.Text != "inputs" && token.Text != "outputs") ) continue;

			var input = token.Text == "inputs";
			var list = ReadList( token.Value );
			if ( list.Error is not null )
			{
				problems?.Add( $"@{token.Text}: {list.Error}" );
				continue;
			}

			foreach ( var entry in list.Entries )
			{
				var type = PortType( entry.TypeName );
				if ( type is null || !CircuitChipPortSpec.IsName( entry.Name ) )
					problems?.Add( $"@{token.Text}: unknown type '{entry.TypeName}' for {entry.Name}" );
				else if ( ports.Any( x => x.IsInput == input && string.Equals( x.Name, entry.Name, StringComparison.OrdinalIgnoreCase ) ) )
					problems?.Add( $"@{token.Text}: '{entry.Name}' is declared twice" );
				else
					ports.Add( new CircuitChipPort { Name = entry.Name, Type = type.Value, IsInput = input } );
			}
		}

		return ports;
	}

	/// <summary>
	/// <paramref name="source"/> with one more port at the end of its @inputs or @outputs list (a
	/// directive line is added when there is none), or null when the name or type can't be added.
	/// </summary>
	public static string Add( string source, bool input, string name, string typeName )
	{
		source ??= "";
		if ( !CircuitChipPortSpec.IsName( name ) || PortType( typeName ) is null ) return null;

		var directive = input ? "inputs" : "outputs";
		CircuitChipToken last = null;
		CircuitChipToken any = null;
		var count = 0;
		foreach ( var token in CircuitChipLexer.Lex( source ).Tokens )
		{
			if ( token.Kind != CircuitChipTokenKind.Directive ) continue;
			any = token;
			if ( token.Text != "inputs" && token.Text != "outputs" && token.Text != "persist" ) continue;

			var list = ReadList( token.Value );
			// Inputs, outputs and persists share one set of variables.
			if ( list.Entries.Any( x => string.Equals( x.Name, name, StringComparison.OrdinalIgnoreCase ) ) ) return null;
			if ( token.Text != directive ) continue;
			if ( list.Error is not null ) return null;
			last = token;
			count += list.Entries.Count;
		}

		if ( count >= CircuitChipPortSpec.MaxPorts ) return null;

		var entry = typeName == "number" ? name : name + ":" + typeName;
		if ( last is not null )
		{
			var line = source.Substring( last.Start, last.Length );
			var head = 1 + last.Text.Length;
			var at = last.Value.Length == 0 ? head : line.IndexOf( last.Value, head, StringComparison.Ordinal ) + last.Value.Length;
			return source.Insert( last.Start + at, " " + entry );
		}

		var added = "@" + directive + " " + entry;
		if ( any is null ) return added + "\n" + source;

		var end = any.Start + any.Length;
		// Keep a Windows line ending whole.
		if ( end > 0 && source[end - 1] == '\r' ) end--;
		return source.Insert( end, "\n" + added );
	}

	/// <summary>
	/// A short line naming a chip's ports, for the tool: "A, Pos:vector" or "none".
	/// </summary>
	public static string Summary( List<CircuitChipPort> ports, bool input, int most = 6 )
	{
		var names = ports.Where( x => x.IsInput == input )
			.Select( x => x.Type == CircuitType.Number ? x.Name : x.Name + ":" + x.Type.ToString().ToLowerInvariant() ).ToList();
		if ( names.Count == 0 ) return "none";
		var more = names.Count - most;
		return string.Join( ", ", names.Take( most ) ) + (more > 0 ? $" +{more}" : "");
	}
}
