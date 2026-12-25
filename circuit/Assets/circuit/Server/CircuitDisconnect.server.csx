/// <summary>Only Circuit-owned wires are modified.</summary>
public static class CircuitDisconnect
{
	public static void All( CircuitComponent part )
	{
		if ( !Networking.IsHost || !part.IsValid() ) return;
		if ( CircuitSystem.State().Listeners.TryGetValue( part, out var targets ) )
			foreach ( var target in targets.ToList() )
				if ( target.IsValid() )
					foreach ( var wire in target.Wires.ToList() )
						if ( wire is not null && wire.Source == part ) CircuitWiring.RemoveWire( target, wire );
		foreach ( var wire in part.Wires.ToList() )
			if ( wire is not null ) CircuitWiring.RemoveWire( part, wire );
	}
}
