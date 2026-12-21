/// <summary>Local joint walk for a powered Magnet. Reject pickup on traversal overflow.</summary>
public sealed class CircuitMechanismAssembly
{
	readonly HashSet<GameObject> roots = new();
	readonly List<GameObject> pending = new();
	const int Limit = 64;
	int remaining;

	public void Clear()
	{
		roots.Clear();
		pending.Clear();
	}

	bool Add( GameObject end )
	{
		if ( !end.IsValid() || roots.Contains( end.Root ) || ToolMode.IsWorldObject( end.Root ) ) return true;
		if ( roots.Count >= Limit ) return false;
		roots.Add( end.Root );
		pending.Add( end.Root );
		return true;
	}

	bool Visit( Joint joint )
	{
		if ( --remaining < 0 ) return false;
		if ( !joint.IsValid() || !joint.Active || joint.IsBroken ) return true;
		return Add( joint.GameObject ) && Add( joint.Body ) && Add( joint.Object1 ) && Add( joint.Object2 );
	}

	public bool Collect( GameObject start )
	{
		Clear();
		remaining = 512;
		roots.Add( start.Root );
		pending.Add( start.Root );
		for ( int i = 0; i < pending.Count; i++ )
		{
			var root = pending[i];
			foreach ( var joint in root.Components.GetAll<Joint>( FindMode.EverythingInSelfAndDescendants ) )
				if ( !Visit( joint ) ) return false;
			foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
			{
				if ( --remaining < 0 ) return false;
				if ( !body.Active || body.Joints is null ) continue;
				foreach ( var joint in body.Joints ) if ( !Visit( joint ) ) return false;
			}
			foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
			{
				if ( --remaining < 0 ) return false;
				if ( !collider.Active || collider.Joints is null ) continue;
				foreach ( var joint in collider.Joints ) if ( !Visit( joint ) ) return false;
			}
		}
		return true;
	}

	public bool Excludes( GameObject root )
	{
		if ( roots.Contains( root ) ) return true;
		// Before physics publishes a new reverse joint, only its component knows the other end.
		int left = Limit;
		foreach ( var joint in root.Components.GetAll<Joint>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( --left < 0 ) return true;
			if ( joint.Active && !joint.IsBroken && joint.Body.IsValid() && roots.Contains( joint.Body.Root ) ) return true;
		}
		return false;
	}
}
