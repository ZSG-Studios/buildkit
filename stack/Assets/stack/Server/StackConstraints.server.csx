/// <summary>
/// The welds and no-collide filters between stacked copies. Each lives on a child object of the copy,
/// tagged "constraint" like Sandbox's own, so it goes when the copy is removed or undone, and the
/// weld and no-collide tools' reload can still find and remove it.
/// </summary>
public static class StackConstraints
{
	/// <summary>
	/// Rigidly welds <paramref name="copy"/> to <paramref name="other"/> where they are now.
	/// <paramref name="collide"/> says whether the two still collide with each other.
	/// </summary>
	public static GameObject Weld( GameObject copy, GameObject other, bool collide, Connection owner )
	{
		if ( !copy.IsValid() || !other.IsValid() || copy == other ) return null;

		var go = Child( copy, "stack weld" );
		var joint = go.AddComponent<FixedJoint>();
		joint.Attachment = Joint.AttachmentMode.Auto;
		joint.Body = other;
		joint.EnableCollision = collide;
		joint.AngularFrequency = 0;
		joint.LinearFrequency = 0;

		return Spawn( go, owner );
	}

	/// <summary>
	/// Stops <paramref name="copy"/> and <paramref name="other"/> colliding with each other.
	/// </summary>
	public static GameObject NoCollide( GameObject copy, GameObject other, Connection owner )
	{
		if ( !copy.IsValid() || !other.IsValid() || copy == other ) return null;

		var go = Child( copy, "stack no collide" );
		var filter = go.AddComponent<PhysicsFilter>();
		filter.Body = other;

		return Spawn( go, owner );
	}

	static GameObject Child( GameObject parent, string name )
	{
		var go = new GameObject( false, name );
		go.Parent = parent;
		go.LocalPosition = Vector3.Zero;
		go.LocalRotation = Rotation.Identity;
		go.Tags.Add( "constraint" );
		return go;
	}

	static GameObject Spawn( GameObject go, Connection owner )
	{
		if ( owner is not null ) Ownable.Set( go, owner );
		go.NetworkSpawn();
		return go;
	}
}
