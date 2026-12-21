/// <summary>Reject cross-root delegation even for incoming links and disabled components.</summary>
public static class SafeguardLinks
{
	static bool Crosses( GameObject root, GameObject from, GameObject to ) =>
		(from.IsValid() && from.Root == root) != (to.IsValid() && to.Root == root);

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
