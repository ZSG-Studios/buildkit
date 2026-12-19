/// <summary>
/// Bone and attachment picks find the nearest one on the model, and are refused on models without.
/// </summary>
public static class AlignPickModelTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var citizen = scene.Citizen( new Vector3( 0, 600, 0 ) );
			var renderer = citizen.GetComponent<SkinnedModelRenderer>();
			var set = new AlignConstructSet();
			var hit = citizen.GetBounds().Center;

			var boneHit = AlignModelPoints.NearestBone( citizen, hit );
			check.True( boneHit.HasValue, "the citizen has bones" );
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.Bone, citizen, hit, Vector3.Forward ), "bone pick allowed" );
			if ( boneHit.HasValue && set.Count > 0 )
			{
				check.Near( boneHit.Value, set.Items[0].WorldOrigin(), 0.01f, "at the nearest bone" );
				foreach ( var bone in renderer.Model.Bones.AllBones )
				{
					if ( renderer.TryGetBoneTransform( bone.Name, out var tx ) && tx.Position.Distance( hit ) < boneHit.Value.Distance( hit ) - 0.01f )
						check.True( false, $"bone {bone.Name} is nearer than the one picked" );
				}
			}

			var attachmentHit = AlignModelPoints.NearestAttachment( citizen, hit + Vector3.Up * 30 );
			check.True( attachmentHit.HasValue, "the citizen has attachments" );
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.Attachment, citizen, hit + Vector3.Up * 30, Vector3.Forward ), "attachment pick allowed" );
			if ( attachmentHit.HasValue && set.Count > 1 )
				check.Near( attachmentHit.Value, set.Items[1].WorldOrigin(), 0.01f, "at the nearest attachment" );

			var box = scene.Box( new Vector3( 0, 700, 0 ) );
			var centre = box.GetBounds().Center;
			check.Equal( "align.refuse.no_bones", AlignTestScene.Pick( set, AlignPickMode.Bone, box, centre, Vector3.Up ), "a box has no bones" );
			if ( AlignModelPoints.NearestAttachment( box, centre ) is null )
				check.Equal( "align.refuse.no_attachments", AlignTestScene.Pick( set, AlignPickMode.Attachment, box, centre, Vector3.Up ), "a model without attachments" );
			check.True( AlignModelPoints.NearestBone( null, centre ) is null, "no object, no bone" );
			check.True( AlignModelPoints.NearestAttachment( null, centre ) is null, "no object, no attachment" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
