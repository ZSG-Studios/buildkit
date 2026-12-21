/// <summary>Check the complete list before registering a loaded component. Never rewrite saved wires.</summary>
public static class CircuitWireFormat
{
	public static bool Accepts( CircuitComponent component )
	{
		if ( !component.IsValid() || component.Wires is null || component.Wires.Count > CircuitWireEnds.Max ) return false;
		var wires = component.Wires;
		for ( var i = 0; i < wires.Count; i++ )
		{
			var wire = wires[i];
			if ( wire is null || wire.Format != 1 || wire.Link is not null ) return false;
			// Do not require a resolved or enabled source during a staged paste.
			if ( wire.Combine != 0 && (!CircuitCombine.Valid( wire.Combine, component.Ports.FindInput( wire.Input ) ) ||
				string.IsNullOrEmpty( wire.Output )) ) return false;
			for ( var j = 0; j < i; j++ )
			{
				var other = wires[j];
				if ( !string.Equals( wire.Input, other.Input, StringComparison.OrdinalIgnoreCase ) ) continue;
				if ( wire.Combine == 0 || wire.Combine != other.Combine ) return false;
				if ( wire.Source is not null && wire.Source == other.Source &&
					string.Equals( wire.Output, other.Output, StringComparison.OrdinalIgnoreCase ) ) return false;
			}
		}

		return true;
	}
}
