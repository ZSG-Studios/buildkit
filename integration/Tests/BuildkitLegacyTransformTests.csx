/// <summary>
/// Preserve a saved 10 by 4 by 4 Ranger envelope through a Blueprint round trip.
/// Its nonuniform transform must survive even when it differs from new placement.
/// </summary>
public static class BuildkitLegacyTransformTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var look = CircuitLooks.Find( "sensor.ranger" );
			if ( look is null || look.ModelPath != "circuit/field/ranger.vmdl" ) return "official Ranger housing unavailable";
			var model = look.Model();
			if ( model is null || model.IsError ) return "invalid Ranger model";
			var bounds = model.Bounds;
			check.Near( Vector3.Zero, bounds.Center, 0.001f, "Ranger mesh is centered" );
			var size = new Vector3( 10, 4, 4 );
			var scale = new Vector3( size.x / bounds.Size.x, size.y / bounds.Size.y, size.z / bounds.Size.z );
			check.True( scale.x != scale.y && scale.y != scale.z, "saved Ranger uses a nonuniform transform" );
			var angle = Rotation.FromYaw( 90 );
			var source = new GameObject( false, "bk_legacy_ranger" );
			rig.Track( new[] { source } );
			source.Tags.Add( "removable" );
			source.WorldPosition = rig.Base;
			source.WorldRotation = angle;
			source.WorldScale = scale;
			source.AddComponent<ModelRenderer>().Model = model;
			var collider = source.AddComponent<BoxCollider>();
			collider.Center = bounds.Center;
			collider.Scale = bounds.Size;
			source.AddComponent<Rigidbody>().MotionEnabled = false;
			source.AddComponent<CircuitRanger>().CatalogId = "sensor.ranger";
			Ownable.Set( source, rig.Caller );
			source.Enabled = true;

			// Round-trip the serialized save through the host loader, without a user library.
			var text = rig.Copy( source );
			if ( text is null ) return "legacy copy refused " + rig.LastReason;
			var saved = BlueprintData.Read( text );
			if ( saved is null || saved.Count != 1 ) return "expected one serialized legacy root";
			if ( BlueprintHost.Hooks().Clear( rig.Caller ).Refused ) return "failed to clear held copy";
			var refusal = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			if ( refusal is not null ) return "legacy upload refused " + refusal;
			var offset = new Vector3( 0, 0, 400 );
			var roots = rig.Paste( offset );
			if ( roots.Count != 1 || roots[0] == source ) return "expected one new Ranger " + rig.LastReason;
			var copy = roots[0];
			var ranger = copy.GetComponent<CircuitRanger>();
			var renderer = copy.GetComponent<ModelRenderer>();
			var box = copy.GetComponent<BoxCollider>();
			if ( !ranger.IsValid() || !renderer.IsValid() || renderer.Model is null || renderer.Model.IsError || !box.IsValid() )
				return "missing restored Ranger, renderer or box collider";
			check.Equal( "sensor.ranger", ranger.CatalogId, "legacy component identity" );
			check.Near( rig.Base + offset - Vector3.Up * saved.Bounds.Mins.z, copy.WorldPosition, 0.01f, "surface placement" );
			check.Near( angle.Forward, copy.WorldRotation.Forward, 0.001f, "beam direction" );
			check.Near( angle.Up, copy.WorldRotation.Up, 0.001f, "up direction" );
			check.Near( scale, copy.WorldScale, 0.0001f, "nonuniform saved scale" );
			check.Equal( model.Name, renderer.Model.Name, "official Ranger model retained" );
			check.Near( size, renderer.Model.Bounds.Size * copy.WorldScale, 0.01f, "scaled mesh dimensions" );
			check.True( box.Enabled && !box.IsTrigger, "solid collision restored" );
			check.Near( Vector3.Zero, box.Center, 0.001f, "centered collider" );
			check.Near( size, box.Scale * copy.WorldScale, 0.01f, "scaled collision dimensions" );
		}
		finally
		{
			rig.Clean();
		}
		return check.Result();
	}
}
