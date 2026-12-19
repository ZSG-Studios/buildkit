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
				if ( !go.Enabled || objects.Contains( go ) ) continue;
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
	/// Switches the joints <see cref="Defer"/> recorded back on and sends the change to clients.
	/// </summary>
	public static void Release( List<GameObject> objects, List<Component> components )
	{
		foreach ( var go in objects )
		{
			if ( !go.IsValid() || go.IsDestroyed ) continue;
			go.Enabled = true;
			Refresh( go );
		}

		foreach ( var component in components )
		{
			if ( !component.IsValid() ) continue;
			component.Enabled = true;
			Refresh( component.GameObject );
		}

		objects.Clear();
		components.Clear();
	}

	static void Refresh( GameObject go )
	{
		if ( go.Network.Active ) go.Network.Refresh();
		else if ( go.Root.IsValid() && go.Root.Network.Active ) go.Root.Network.Refresh();
	}
}
