/// <summary>Recover the original mounting point before limiting a new Screen proposal.</summary>
public static class CircuitEditPoseTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var wall = new Transform( new Vector3( 213, -107, 64 ), new Angles( 27, 53, -19 ).ToRotation() );
		Mount( check, wall, "display.console_screen", "display.monitor", 2.5f, 2.5f, 2f );
		Mount( check, wall, "display.monitor", "display.monitor", 1f, 1f, 1f );
		Mount( check, wall, "display.monitor", "display.console_screen", 3f, 1f, 1f );
		Mount( check, wall, "display.monitor", "display.monitor", 2.5f, 3f, 2f );
		Mount( check, wall, "display.console_screen", "display.text_screen", 2f, 0.25f, 0.5f );
		Mount( check, wall, "display.text_screen", "display.monitor", 0.5f, 1.75f, 1.75f );
		return check.Result();
	}

	static void Mount( CircuitCheck check, Transform wall, string from, string to, float saved, float requested, float expected )
	{
		var old = CircuitLooks.Find( from );
		var next = CircuitLooks.Find( to );
		var label = $"{from} {saved} to {to} {requested}";
		if ( old is null || next is null || old.Model() is null || old.Model().IsError ||
			next.Model() is null || next.Model().IsError )
		{
			check.True( false, label + " needs both Screen models" );
			return;
		}

		// A save scales the entire calibrated offset, including an off-centre model pivot.
		// Deliberately avoid the new-placement clamp when constructing the existing root.
		var normal = CircuitLooks.Place( wall, old );
		var origin = wall.Position + (normal.Position - wall.Position) * saved;
		var root = new GameObject( false, "circuit_test_edit_pose" );
		try
		{
			root.WorldTransform = new Transform( origin, normal.Rotation, normal.Scale * saved );
			var renderer = root.AddComponent<ModelRenderer>();
			renderer.Model = old.Model();
			var box = root.AddComponent<BoxCollider>();
			box.Center = renderer.Model.Bounds.Center;
			box.Scale = renderer.Model.Bounds.Size;
			CircuitField.Fit( old, renderer, box );
			var part = CircuitCatalog.Find( from ).Create( root );
			part.CatalogId = from;
			check.Near( saved, CircuitTvSize.Read( part ), 0.001f, label + " saved size" );

			var basis = CircuitLooks.Place( wall, next );
			var pose = CircuitEditPreview.Pose( part, next, requested );
			var contact = pose.Position - (basis.Position - wall.Position) * expected;
			check.Near( wall.Position, contact, 0.002f, label + " original contact including lateral pivot" );
			check.Near( basis.Scale * expected, pose.Scale, 0.001f, label + " proposed size" );
			check.Near( basis.Rotation.Forward, pose.Rotation.Forward, 0.001f, label + " facing" );
			check.Near( basis.Rotation.Up, pose.Rotation.Up, 0.001f, label + " roll" );

			// The back face of the proposed physical housing must lie in the mounting plane.
			var bounds = next.Model().Bounds;
			var centre = pose.Position + pose.Rotation * (bounds.Center * pose.Scale);
			var depth = Vector3.Dot( centre - wall.Position, wall.Rotation.Forward );
			check.Near( bounds.Size.x * pose.Scale.x * 0.5f, depth, 0.002f, label + " flush back" );
			check.Near( origin, root.WorldPosition, 0.001f, label + " source unmoved" );
			check.Near( normal.Scale * saved, root.WorldScale, 0.001f, label + " source size unchanged" );
		}
		finally { root.DestroyImmediate(); }
	}
}
