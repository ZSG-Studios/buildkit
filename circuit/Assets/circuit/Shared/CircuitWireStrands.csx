/// <summary>One object that wires end on or bend around. It is measured again only after it moved.</summary>
public sealed class CircuitWireNode
{
	public GameObject Object;
	public Vector3 Center;
	public CircuitWireStrands Owner;
	public Action Hook;
	public bool Dirty;
	/// <summary>A bend is fixed to this object, so turning it in place moves wires too.</summary>
	public bool Bends;
	public bool Lost;
	public readonly List<CircuitWireStrand> Strands = new();

	public void Moved()
	{
		if ( Dirty ) return;
		Dirty = true;
		Owner.Moved.Add( this );
	}
}

/// <summary>One wire's path on this machine: its two ends and the bends between them.</summary>
public sealed class CircuitWireStrand
{
	public CircuitWire Wire;
	public CircuitRoute Route;
	public int Paint;
	/// <summary>The part and output an Automatic wire takes its colour from.</summary>
	public Component Part;
	public string Output;
	/// <summary>Its colour now, as <c>CircuitWireColour</c> numbers them.</summary>
	public int Tone;
	public CircuitWireNode Source;
	public CircuitWireNode Target;
	public readonly List<CircuitWireNode> Nodes = new();
	public readonly List<Vector3> Points = new();
	public int Stamp;

	/// <summary>Where the held lines keep this strand.</summary>
	public CircuitWireLot Lot;
	public int First;
	public bool Whole;
	/// <summary>Which line object draws it as a cable.</summary>
	public CircuitCableBatch Batch;

	public int Segments => Route is null ? 1 : Route.Points.Count + 1;

	public void Resolve()
	{
		Points.Clear();
		var at = Source.Center;
		Points.Add( at );
		if ( Route is not null )
			foreach ( var bend in Route.Points )
			{
				if ( bend is not null ) at = bend.Resolve( at );
				Points.Add( at );
			}
		Points.Add( Target.Center );
	}
}

/// <summary>
/// Wire paths that stay as they are until something they touch moves. The engine reports each moved object, so a
/// build that stands still costs nothing here.
/// </summary>
public sealed class CircuitWireStrands
{
	public readonly List<CircuitWireNode> Moved = new();
	/// <summary>The strands the last <see cref="Update"/> resolved again.</summary>
	public readonly List<CircuitWireStrand> Changed = new();
	/// <summary>Automatic wires from an output whose kind follows what arrives, as an If's: their colour can change at any time.</summary>
	public readonly List<CircuitWireStrand> Varying = new();
	readonly Dictionary<GameObject, CircuitWireNode> nodes = new();
	readonly List<CircuitWireNode> all = new();
	int stamp;
	int next;
	int nextVarying;

	public int NodeCount => all.Count;

	public CircuitWireStrand Add( GameObject source, GameObject target, CircuitWire wire, CircuitRoute route, int paint )
	{
		var strand = new CircuitWireStrand { Wire = wire, Route = route, Paint = paint };
		strand.Source = Attach( strand, source, false );
		strand.Target = Attach( strand, target, false );
		if ( route is not null )
			foreach ( var bend in route.Points )
				if ( bend is not null && !bend.Fixed && bend.Anchor.IsValid() ) Attach( strand, bend.Anchor, true );
		strand.Resolve();
		return strand;
	}

	CircuitWireNode Attach( CircuitWireStrand strand, GameObject go, bool bends )
	{
		if ( !nodes.TryGetValue( go, out var node ) )
		{
			node = new CircuitWireNode { Object = go, Owner = this, Center = CircuitWireEndpoint.Center( go ) };
			node.Hook = node.Moved;
			go.Transform.OnTransformChanged += node.Hook;
			nodes[go] = node;
			all.Add( node );
		}
		if ( bends ) node.Bends = true;
		if ( !strand.Nodes.Contains( node ) )
		{
			strand.Nodes.Add( node );
			node.Strands.Add( strand );
		}
		return node;
	}

	public void Remove( CircuitWireStrand strand )
	{
		Varying.Remove( strand );
		foreach ( var node in strand.Nodes )
		{
			node.Strands.Remove( strand );
			if ( node.Strands.Count > 0 ) continue;
			Unhook( node );
			nodes.Remove( node.Object );
			all.Remove( node );
			if ( node.Dirty ) Moved.Remove( node );
		}
		strand.Nodes.Clear();
	}

	static void Unhook( CircuitWireNode node )
	{
		if ( node.Object.IsValid() ) node.Object.Transform.OnTransformChanged -= node.Hook;
	}

	public void Clear()
	{
		foreach ( var node in all ) Unhook( node );
		nodes.Clear();
		all.Clear();
		Moved.Clear();
		Changed.Clear();
		Varying.Clear();
	}

	/// <summary>Resolves the strands of every object that moved since the last call into <see cref="Changed"/>.</summary>
	public void Update()
	{
		Changed.Clear();
		if ( Moved.Count == 0 ) return;
		stamp++;
		foreach ( var node in Moved )
		{
			node.Dirty = false;
			var center = node.Object.IsValid() && !node.Object.IsDestroyed ? CircuitWireEndpoint.Center( node.Object ) : node.Center;
			if ( center == node.Center && !node.Bends ) continue;
			node.Center = center;
			foreach ( var strand in node.Strands )
			{
				if ( strand.Stamp == stamp ) continue;
				strand.Stamp = stamp;
				Changed.Add( strand );
			}
		}
		Moved.Clear();
		foreach ( var strand in Changed ) strand.Resolve();
	}

	/// <summary>The next varying wire to look at, each in turn.</summary>
	public CircuitWireStrand NextVarying()
	{
		nextVarying = (nextVarying + 1) % Varying.Count;
		return Varying[nextVarying];
	}

	/// <summary>Measures a few objects again: a new model changes where wires end without moving the object.</summary>
	public void Recheck( int count )
	{
		for ( var i = Math.Min( count, all.Count ); i > 0; i-- )
		{
			next = (next + 1) % all.Count;
			var node = all[next];
			if ( !node.Object.IsValid() || node.Object.IsDestroyed )
			{
				// A bend whose object went away falls back to the point before it.
				if ( !node.Lost && node.Bends ) node.Moved();
				node.Lost = true;
			}
			else if ( CircuitWireEndpoint.Center( node.Object ) != node.Center ) node.Moved();
		}
	}
}
