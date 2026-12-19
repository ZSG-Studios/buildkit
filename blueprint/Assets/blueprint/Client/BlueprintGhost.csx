/// <summary>
/// The paste preview: the held blueprint's models drawn translucent where it would go, tinted by
/// <see cref="BlueprintLook.Ghost"/>. Models load in the background through Sandbox's Duplicator
/// spawner; until they're in, and for building blocks, their bounds are drawn as boxes.
/// </summary>
public sealed class BlueprintGhost
{
	BlueprintData data;
	DuplicatorSpawner spawner;

	/// <summary>
	/// Shows <paramref name="blueprint"/> from now on, or nothing for null.
	/// </summary>
	public void Load( BlueprintData blueprint )
	{
		data = blueprint;
		spawner = blueprint is null ? null : DuplicatorSpawner.FromJson( blueprint.Text );
	}

	/// <summary>
	/// Draws the preview for this frame at <paramref name="at"/>.
	/// </summary>
	public void Draw( DebugOverlaySystem overlay, Transform at, Color tint )
	{
		if ( data is null || overlay is null ) return;

		var models = spawner?.Dupe?.PreviewModels;
		if ( models is null || models.Count == 0 )
		{
			overlay.Box( data.Bounds, tint, 0f, at, false );
			return;
		}

		foreach ( var preview in models )
		{
			var world = at.ToWorld( preview.Transform );
			if ( preview.Model is { IsError: false } model )
				overlay.Model( model, color: tint, transform: world, overlay: false, localBoneTransforms: preview.Bones );
			else if ( !preview.Bounds.Size.IsNearlyZero() )
				overlay.Box( preview.Bounds, tint, 0f, world, false );
		}
	}
}
