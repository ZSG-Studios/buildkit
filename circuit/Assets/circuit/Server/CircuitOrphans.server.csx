//
// Host only. Parts a deleted part fed, waiting for their inputs to go back to unwired.
//

/// <summary>
/// The parts whose source was deleted, each once, one per owner in turn: a player who deletes hundreds of parts at
/// once doesn't hold up another's single button. <see cref="CircuitSystem"/> works it off before its sweep.
/// </summary>
public sealed class CircuitOrphans
{
	readonly HashSet<CircuitComponent> waiting = new();
	readonly Dictionary<Guid, Queue<CircuitComponent>> byOwner = new();
	readonly Queue<Guid> turns = new();

	public int Count => waiting.Count;

	public void Add( CircuitComponent part, Guid owner )
	{
		if ( part is null || !waiting.Add( part ) ) return;
		if ( !byOwner.TryGetValue( owner, out var queue ) )
		{
			byOwner[owner] = queue = new Queue<CircuitComponent>();
			turns.Enqueue( owner );
		}
		queue.Enqueue( part );
	}

	/// <summary>The next part, or null when none waits.</summary>
	public CircuitComponent Take()
	{
		if ( turns.Count == 0 ) return null;
		var owner = turns.Dequeue();
		var queue = byOwner[owner];
		var part = queue.Dequeue();
		if ( queue.Count > 0 ) turns.Enqueue( owner );
		else byOwner.Remove( owner );
		waiting.Remove( part );
		return part;
	}
}
