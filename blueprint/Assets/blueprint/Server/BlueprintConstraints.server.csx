//
// Host only. The paste options that change what comes out of a blueprint: stripping constraints,
// freezing bodies, and holding constraints back until every body of a queued paste is in.
//

/// <summary>
/// Constraint and body handling for pasted objects.
/// </summary>
public static class BlueprintConstraints
{
	/// <summary>
	/// True for an object that only exists to hold a constraint: a joint, a no-collide filter, or the
	/// far end of a weld or rope (tagged "constraint").
	/// </summary>
	public static bool IsConstraintObject( GameObject go )
	{
		return go.Tags.Has( "constraint" ) || go.GetComponent<Joint>( true ).IsValid() || go.GetComponent<PhysicsFilter>( true ).IsValid();
	}

	/// <summary>
	/// Removes every constraint under <paramref name="root"/>: constraint objects below it are destroyed,
	/// joints and no-collide filters on the root itself are removed. Wires (ManualLink) stay.
	/// </summary>
	public static void Strip( GameObject root )
	{
		if ( !root.IsValid() ) return;

		var doomed = root.GetAllObjects( false ).Where( x => x != root && IsConstraintObject( x ) ).ToList();
		foreach ( var go in doomed )
		{
			if ( go.IsValid() ) go.DestroyImmediate();
		}

		foreach ( var joint in root.GetComponents<Joint>( true ).ToList() ) joint.Destroy();
		foreach ( var filter in root.GetComponents<PhysicsFilter>( true ).ToList() ) filter.Destroy();
	}

	/// <summary>
	/// Stops every body under <paramref name="root"/> from moving.
	/// </summary>
	public static void Freeze( GameObject root )
	{
		if ( !root.IsValid() ) return;

		foreach ( var body in root.GetComponentsInChildren<Rigidbody>( true, true ) )
			body.MotionEnabled = false;
	}

	/// <summary>
	/// Switches off every enabled joint under <paramref name="root"/> and records it, so it only joins
	/// bodies once they all exist. A joint on its own object switches off with that object.
	/// </summary>
	public static void Defer( GameObject root, List<GameObject> objects, List<Component> components )
	{
		if ( !root.IsValid() ) return;

		foreach ( var joint in root.GetComponentsInChildren<Joint>( true, true ).ToList() )
		{
			var go = joint.GameObject;
			if ( go != root )
			{
				// Switched off below, so a second joint on the same object is passed over here: no list search.
				if ( !go.Enabled ) continue;
				go.Enabled = false;
				objects.Add( go );
			}
			else if ( joint.Enabled )
			{
				joint.Enabled = false;
				components.Add( joint );
			}
		}
	}

	/// <summary>
	/// Switches the joints <see cref="Defer"/> recorded back on and sends the change to clients, all at once.
	/// </summary>
	public static void Release( List<GameObject> objects, List<Component> components )
	{
		var targets = new List<GameObject>();
		Enable( objects, components, targets );
		foreach ( var target in targets ) Refresh( target );
	}

	/// <summary>
	/// Switches the joints <see cref="Defer"/> recorded back on, together, and fills
	/// <paramref name="targets"/> with the networked objects that must be re-sent for clients to see it:
	/// each once, however many joints it holds (usually the root). Send them with <see cref="Refresh"/>,
	/// a few per tick. <paramref name="networked"/> says which objects are on the network (null: their own
	/// network state).
	/// </summary>
	public static void Enable( List<GameObject> objects, List<Component> components, List<GameObject> targets, System.Func<GameObject, bool> networked = null )
	{
		networked ??= ( GameObject go ) => go.Network.Active;
		var seen = new HashSet<GameObject>( targets );
		foreach ( var go in objects )
		{
			if ( !go.IsValid() || go.IsDestroyed ) continue;
			go.Enabled = true;
			AddTarget( go, seen, targets, networked );
		}

		foreach ( var component in components )
		{
			if ( !component.IsValid() ) continue;
			component.Enabled = true;
			AddTarget( component.GameObject, seen, targets, networked );
		}

		objects.Clear();
		components.Clear();
	}

	static void AddTarget( GameObject go, HashSet<GameObject> seen, List<GameObject> targets, System.Func<GameObject, bool> networked )
	{
		var target = networked( go ) ? go : go.Root;
		if ( !target.IsValid() || !networked( target ) ) return;
		if ( seen.Add( target ) ) targets.Add( target );
	}

	/// <summary>
	/// Re-sends <paramref name="target"/>, a networked object, to clients.
	/// </summary>
	public static void Refresh( GameObject target )
	{
		if ( target.IsValid() && !target.IsDestroyed && target.Network.Active ) target.Network.Refresh();
	}
}
