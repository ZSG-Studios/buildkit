/// <summary>The parts joined to one part by wires, directly or through other parts, on any machine. Nearest first, up to a limit.</summary>
public sealed class CircuitWiredParts
{
	const int Limit = 128;
	readonly HashSet<GameObject> seen = new();
	readonly HashSet<GameObject> roots = new();
	readonly List<GameObject> parts = new();
	readonly List<CircuitWireEnd> ends = new();

	public void Clear()
	{
		seen.Clear();
		roots.Clear();
		parts.Clear();
	}

	public bool Has( GameObject root ) => roots.Contains( root );

	public void Collect( CircuitComponent start )
	{
		Clear();
		Add( start.GameObject );
		for ( var i = 0; i < parts.Count && parts.Count < Limit; i++ )
		{
			foreach ( var part in parts[i].Components.GetAll<CircuitComponent>( FindMode.EverythingInSelf ) )
			{
				Follow( part, true );
				Follow( part, false );
			}
		}
	}

	void Follow( CircuitComponent part, bool inputs )
	{
		CircuitWireEnds.Parse( part.WireEnds, inputs, ends );
		foreach ( var end in ends )
			if ( Guid.TryParse( end.OtherId, out var id ) ) Add( CircuitWireRegistry.Find( id ) );
	}

	void Add( GameObject part )
	{
		if ( !part.IsValid() || parts.Count >= Limit || !seen.Add( part ) ) return;
		parts.Add( part );
		roots.Add( part.Root );
	}
}
