// The script system allows only get/set auto-properties in these classes, and this file must not
// refer to the other help files: they need these types.

/// <summary>What one input or output of a part means.</summary>
public sealed class CircuitHelpPort
{
	public string Id { get; set; }
	public bool Input { get; set; }
	public CircuitType Type { get; set; }
	/// <summary>Takes the first wired type (the If and Select data ports). <see cref="Type"/> is then unused.</summary>
	public bool Any { get; set; }
	public string Range { get; set; }
	public string Default { get; set; }
	public string Text { get; set; }
	public string Key { get; set; }
}

/// <summary>One wire of a part's example. From and To are catalog ids; "#2" marks a second copy.</summary>
public sealed class CircuitHelpWire
{
	public string From { get; set; }
	public string FromPort { get; set; }
	public string To { get; set; }
	public string ToPort { get; set; }

	/// <summary>The catalog id of an example part, without its copy number.</summary>
	public static string PartId( string name )
	{
		var at = name.IndexOf( '#' );
		return at < 0 ? name : name.Substring( 0, at );
	}
}

/// <summary>Everything written about one part.</summary>
public sealed class CircuitHelpEntry
{
	public CircuitHelpEntry( string id, string text, string example )
	{
		Id = id;
		Text = text;
		ExampleText = example;
		// The phrase keys in circuit.lang, without '#'.
		Key = "circuit.help.part." + id;
		ExampleKey = "circuit.help.example." + id;
		Ports = new List<CircuitHelpPort>();
		Wires = new List<CircuitHelpWire>();
	}

	public string Id { get; set; }
	/// <summary>What the part does.</summary>
	public string Text { get; set; }
	public string ExampleText { get; set; }
	public string Key { get; set; }
	public string ExampleKey { get; set; }
	public List<CircuitHelpPort> Ports { get; set; }
	public List<CircuitHelpWire> Wires { get; set; }

	public CircuitHelpPort Port( string id, bool input ) =>
		Ports.FirstOrDefault( x => x.Input == input && string.Equals( x.Id, id, StringComparison.OrdinalIgnoreCase ) );

	public CircuitHelpEntry Port( string id, bool input, CircuitType type, bool any, string range, string fallback, string text )
	{
		Ports.Add( new CircuitHelpPort
		{
			Id = id, Input = input, Type = type, Any = any, Range = range, Default = fallback, Text = text,
			Key = "circuit.help.port." + Id + (input ? ".in." : ".out.") + id + ".text"
		} );
		return this;
	}

	public CircuitHelpEntry Wire( string from, string fromPort, string to, string toPort )
	{
		Wires.Add( new CircuitHelpWire { From = from, FromPort = fromPort, To = to, ToPort = toPort } );
		return this;
	}
}

/// <summary>A general page of the guide, not about one part.</summary>
public sealed class CircuitHelpTopic
{
	public CircuitHelpTopic( string id, string title, string body )
	{
		Id = id;
		Title = title;
		Body = body;
		Key = "circuit.help.topic." + id;
	}

	public string Id { get; set; }
	public string Title { get; set; }
	public string Body { get; set; }
	public string Key { get; set; }
}
