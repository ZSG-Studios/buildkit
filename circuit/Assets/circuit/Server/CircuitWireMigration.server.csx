/// <summary>Check the complete list before registering a loaded component. Never rewrite saved wires.</summary>
public static class CircuitWireFormat
{
	public static bool Accepts( CircuitComponent component )
	{
		if ( !component.IsValid() || component.Wires is null ) return false;
		foreach ( var wire in component.Wires )
		{
			// References can still be resolving here. Only inspect the serialized schema.
			if ( wire is null || wire.Format != 1 || wire.Link is not null ) return false;
		}

		return true;
	}
}
