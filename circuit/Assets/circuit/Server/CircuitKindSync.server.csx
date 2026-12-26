//
// Host only. Tells players which kind of value an If, a Select or another open output carries.
//

/// <summary>What <see cref="CircuitKindSync"/> keeps between ticks.</summary>
public sealed class CircuitKindSyncState
{
	public readonly HashSet<CircuitComponent> Waiting = new();
	public readonly List<CircuitComponent> Pass = new();

	/// <summary>Simulated seconds.</summary>
	public double Clock;
}

/// <summary>
/// Keeps <see cref="CircuitComponent.OutputKinds"/> up to date: only the kind, never the value. A change is sent
/// with the next tick, then that part waits <see cref="Seconds"/>, so a flickering Select sends its latest kind a
/// few times a second at most. Parts whose outputs all have a fixed kind never get here.
/// </summary>
public static class CircuitKindSync
{
	/// <summary>The shortest time between two changes of one part.</summary>
	public const double Seconds = 0.25;

	static readonly CircuitKindSyncState state = new();

	/// <summary>An output, a wire or a Secret of <paramref name="part"/> may have changed: look at it next tick.</summary>
	public static void Changed( CircuitComponent part, CircuitComponentEntry entry )
	{
		if ( entry.OpenOutputs ) state.Waiting.Add( part );
	}

	/// <summary>The sweep's look at a part nobody reported: it waits only when its text is out of date, so parts
	/// that keep their kinds cost nothing.</summary>
	public static void Recheck( CircuitComponent part, CircuitComponentEntry entry )
	{
		if ( entry.OpenOutputs && !CircuitOutputKinds.Current( part, part.OutputKinds ) ) state.Waiting.Add( part );
	}

	/// <summary>The last wire into <paramref name="part"/> is gone, so a Number 0 on it is no value again.</summary>
	public static void Emptied( CircuitComponentEntry entry ) => entry.KindsEmptied = true;

	public static void Step( float delta )
	{
		state.Clock += delta;
		if ( state.Waiting.Count == 0 ) return;

		state.Pass.Clear();
		state.Pass.AddRange( state.Waiting );
		foreach ( var part in state.Pass )
		{
			var entry = part.IsValid() ? CircuitSystem.Entry( part ) : null;
			if ( entry is null )
			{
				state.Waiting.Remove( part );
				continue;
			}

			var text = CircuitOutputKinds.Write( part, entry.KindsEmptied ? "" : part.OutputKinds );
			if ( text != part.OutputKinds )
			{
				// Taking everything back is never held up: a Secret may have been wired in.
				if ( text.Length > 0 && state.Clock < entry.KindsDue ) continue;
				part.OutputKinds = text;
				entry.KindsDue = state.Clock + Seconds;
			}
			entry.KindsEmptied = false;
			state.Waiting.Remove( part );
		}
		state.Pass.Clear();
	}
}
