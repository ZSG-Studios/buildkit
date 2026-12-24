/// <summary>Reject cross-root delegation even for incoming links and disabled components.</summary>
public static class SafeguardLinks
{
	static bool Crosses( GameObject root, GameObject from, GameObject to ) =>
		(from.IsValid() && from.Root == root) != (to.IsValid() && to.Root == root);

	/// <summary>Every joint, rope and manual link between two roots, as matching lists. Walks the whole scene.</summary>
	public static void Collect( Scene scene, List<GameObject> from, List<GameObject> to )
	{
		foreach ( var go in scene.GetAllObjects( false ) )
		{
			foreach ( var part in go.Components.GetAll( FindMode.EverythingInSelf ) )
			{
				if ( part is ManualLink link ) Add( from, to, go, link.Body );
				if ( part is VerletRope rope ) Add( from, to, go, rope.Attachment );
				if ( part is Joint joint )
				{
					Add( from, to, go, joint.Body );
					Add( from, to, go, joint.AnchorBody );
				}
			}
		}
	}

	/// <summary>A root and every loose object joined to it, directly or through others. The map is not followed.</summary>
	public static List<GameObject> Assembly( List<GameObject> from, List<GameObject> to, GameObject root )
	{
		var found = new List<GameObject> { root };
		for ( var i = 0; i < found.Count; i++ )
		{
			for ( var k = 0; k < from.Count; k++ )
			{
				var next = from[k] == found[i] ? to[k] : to[k] == found[i] ? from[k] : null;
				if ( next.IsValid() && !found.Contains( next ) && !SafeguardBodies.IsCityRoot( next ) &&
					!SafeguardPhysicsTags.IsPlayer( next ) &&
					next.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) is not null ) found.Add( next );
			}
		}
		return found;
	}

	static void Add( List<GameObject> from, List<GameObject> to, GameObject a, GameObject b )
	{
		if ( !a.IsValid() || !b.IsValid() || a.Root == b.Root ) return;
		from.Add( a.Root );
		to.Add( b.Root );
	}

	public static bool Isolated( Scene scene, GameObject root )
	{
		foreach ( var go in scene.GetAllObjects( false ) )
		{
			foreach ( var part in go.Components.GetAll( FindMode.EverythingInSelf ) )
			{
				if ( part is ManualLink link && Crosses( root, go, link.Body ) ) return false;
				if ( part is VerletRope rope && Crosses( root, go, rope.Attachment ) ) return false;
				if ( part is Joint joint && (Crosses( root, go, joint.Body ) ||
					(joint.AnchorBody.IsValid() && Crosses( root, go, joint.AnchorBody )) ) ) return false;
			}
		}
		return true;
	}
}
