/// <summary>
/// Host only. Finds named points on a model (bones and attachments) near a clicked position.
/// </summary>
public static class AlignModelPoints
{
	/// <summary>
	/// The world position of the bone nearest <paramref name="near"/> on the clicked object's
	/// animated model, or null when it has no bones.
	/// </summary>
	public static Vector3? NearestBone( GameObject clicked, Vector3 near )
	{
		var renderer = FindSkinned( clicked );
		if ( !renderer.IsValid() || renderer.Model is null ) return null;

		Vector3? best = null;
		foreach ( var bone in renderer.Model.Bones.AllBones )
		{
			if ( !renderer.TryGetBoneTransform( bone.Name, out var world ) ) continue;
			best = Closer( best, world.Position, near );
		}

		return best;
	}

	/// <summary>
	/// The world position of the attachment nearest <paramref name="near"/> on the clicked object's
	/// model, or null when it has no attachments.
	/// </summary>
	public static Vector3? NearestAttachment( GameObject clicked, Vector3 near )
	{
		var renderer = FindModel( clicked );
		if ( !renderer.IsValid() || renderer.Model is null ) return null;

		Vector3? best = null;
		for ( int i = 0; i < renderer.Model.AttachmentCount; i++ )
		{
			var local = renderer.Model.GetAttachment( i );
			if ( !local.HasValue ) continue;

			best = Closer( best, renderer.WorldTransform.PointToWorld( local.Value.Position ), near );
		}

		return best;
	}

	static Vector3? Closer( Vector3? best, Vector3 candidate, Vector3 near )
	{
		if ( best is null ) return candidate;

		return candidate.Distance( near ) < best.Value.Distance( near ) ? candidate : best;
	}

	/// <summary>
	/// The animated renderer on the clicked object, or else on the object it belongs to.
	/// </summary>
	static SkinnedModelRenderer FindSkinned( GameObject clicked )
	{
		if ( !clicked.IsValid() ) return null;

		var own = clicked.GetComponent<SkinnedModelRenderer>();
		return own.IsValid() ? own : AlignMover.MovableRoot( clicked ).GetComponentInChildren<SkinnedModelRenderer>();
	}

	/// <summary>
	/// The model renderer on the clicked object, or else on the object it belongs to.
	/// </summary>
	static ModelRenderer FindModel( GameObject clicked )
	{
		if ( !clicked.IsValid() ) return null;

		var own = clicked.GetComponent<ModelRenderer>();
		return own.IsValid() ? own : AlignMover.MovableRoot( clicked ).GetComponentInChildren<ModelRenderer>();
	}
}
