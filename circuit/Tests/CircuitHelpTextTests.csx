/// <summary>
/// Every part and every port a real part has is explained, nothing explains a port that isn't
/// there, and every example wires real ports that fit each other.
/// </summary>
public static class CircuitHelpTextTests
{
	// Help for parts of optional add-ons, which may not be installed.
	static readonly string[] External = { "kestrel.turret" };

	public static string Run()
	{
		var check = new CircuitCheck();
		var made = new List<GameObject>();
		var parts = new Dictionary<string, CircuitComponent>();

		try
		{
			// The catalog's own factories, so ports come from the real components.
			foreach ( var entry in CircuitCatalog.Builtins() )
			{
				var go = new GameObject( true, "circuit_help_test" );
				made.Add( go );
				var part = entry.Create( go );
				check.True( part.IsValid(), $"{entry.Id} makes a component (excluded on this server?)" );
				if ( part.IsValid() ) parts[entry.Id] = part;
			}

			// Door hardware is fitted by the door tool, not listed in the catalog.
			var door = new GameObject( true, "circuit_help_test_door" );
			made.Add( door );
			parts["control.door"] = door.AddComponent<CircuitDoorDevice>();

			// Parts other add-ons register, when they are installed.
			foreach ( var entry in CircuitExtensions.Snapshot().Where( x => x.IsExtension ) )
			{
				var go = CircuitExtensions.BodyOf( entry.Id )?.Invoke() ?? new GameObject( true, "circuit_help_test" );
				made.Add( go );
				var part = entry.Create( go );
				if ( part.IsValid() ) parts[entry.Id] = part;
			}

			foreach ( var (id, part) in parts )
			{
				// Gates grow inputs C to H as they are wired.
				if ( part is CircuitMultiGate multi && multi.Expandable ) multi.Slots = 255;

				var help = CircuitHelpText.Find( id );
				check.True( help is not null, $"{id} has help" );
				if ( help is null ) continue;

				check.True( !string.IsNullOrWhiteSpace( help.Text ), $"{id} says what it does" );
				check.True( !string.IsNullOrWhiteSpace( help.ExampleText ) && help.Wires.Count > 0, $"{id} has an example" );

				var ports = part.Ports.Inputs.Concat( part.Ports.Outputs ).ToList();
				foreach ( var port in ports )
				{
					var side = port.IsInput ? "input" : "output";
					var text = help.Port( port.Id, port.IsInput );
					check.True( !string.IsNullOrWhiteSpace( text?.Text ), $"{id} {side} {port.Id} has text" );
					if ( text is null ) continue;
					check.True( text.Any == (port.Auto || port.Any) && (text.Any || text.Type == port.Type),
						$"{id} {side} {port.Id} says {(text.Any ? "any" : text.Type.ToString())}, the part has {(port.Auto || port.Any ? "any" : port.Type.ToString())}" );
				}

				foreach ( var text in help.Ports )
					check.True( ports.Any( x => x.IsInput == text.Input && x.Id == text.Id ), $"{id} explains a port it has: {text.Id}" );

				foreach ( var wire in help.Wires )
				{
					var from = parts.GetValueOrDefault( CircuitHelpWire.PartId( wire.From ) );
					var to = parts.GetValueOrDefault( CircuitHelpWire.PartId( wire.To ) );
					var output = from?.Ports.FindOutput( wire.FromPort );
					var input = to?.Ports.FindInput( wire.ToPort );
					var name = $"{id} example {wire.From}.{wire.FromPort} > {wire.To}.{wire.ToPort}";
					check.True( output is not null && input is not null, name + " names real ports" );
					// An untyped port takes whatever the other end carries.
					if ( output is not null && input is not null )
						check.True( output.Auto || input.Auto || output.Any || input.Any || CircuitTypes.Compatible( output.Type, input.Type ), name + " fits" );
				}

				check.True( help.Wires.Any( x => CircuitHelpWire.PartId( x.From ) == id || CircuitHelpWire.PartId( x.To ) == id ),
					$"{id} is used by its own example" );
			}

			foreach ( var help in CircuitHelpText.All() )
				check.True( parts.ContainsKey( help.Id ) || External.Contains( help.Id ), $"help for {help.Id}, which is no part" );

			check.True( CircuitHelpText.Topics().Count > 0 && CircuitHelpText.Topics().All( x => !string.IsNullOrWhiteSpace( x.Body ) ), "the guide pages have text" );
		}
		finally
		{
			foreach ( var go in made ) go.Destroy();
			CircuitSystem.Prune();
		}

		return check.Result();
	}
}
