/// <summary>Only Circuit-owned wires are modified. Refuse an operation with unresolved native links.</summary>
public static class CircuitDisconnect
{
	public static bool HasNative( CircuitComponent part )
	{
		if ( part.NativeLinked() ) return true;
		foreach ( var link in part.GameObject.Root.GetComponentsInChildren<ManualLink>( true, true ) )
		{
			if ( link.SignalSource == part || link.SignalTarget == part ) return true;
			if ( !link.Body.IsValid() ) continue;
			var pair = link.Body.GetComponent<ManualLink>( true );
			if ( pair.IsValid() && (pair.SignalSource == part || pair.SignalTarget == part) ) return true;
		}
		return false;
	}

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
