/// <summary>Pixels must retire the previous reading without adding a name over the authored monitor.</summary>
public static class CircuitDigitalLabelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "digital label test requires the scene camera";
		var mounted = CircuitLooks.Find( "display.digital_screen" );
		var model = mounted?.Model();
		if ( model is null || model.IsError || model.Name != "circuit/field/monitor.vmdl" || !mounted.Field ||
			CircuitLooks.Find( "display.text_screen" )?.Model() != model )
			return "Text and Pixels require the same authored field monitor";
		var pool = CircuitLookPanels.Ensure( scene );
		var root = new GameObject( false, "circuit_test_digital_label" );
		try
		{
			var renderer = root.AddComponent<ModelRenderer>();
			renderer.Model = model;
			var prior = root.AddComponent<CircuitTextScreen>( false );
			prior.CatalogId = "display.text_screen";
			var screen = root.AddComponent<CircuitDigitalScreen>( false );
			screen.CatalogId = mounted.Id;
			const string reading = "FN 842";
			var at = camera.WorldPosition + camera.WorldRotation.Forward * 96f;
			var normal = Rotation.LookAt( -camera.WorldRotation.Forward, camera.WorldRotation.Up );
			var rotations = new[] { normal, normal * Rotation.FromYaw( 37 ), normal * Rotation.FromPitch( 24 ) };
			var bounds = model.Bounds;
			foreach ( var rotation in rotations )
			{
				var surface = new Transform( at, rotation );
				foreach ( var factor in new[] { 0.5f, 1f, 2f } )
				{
					screen.Enabled = false;
					root.WorldTransform = CircuitTvSize.Place( surface, mounted, factor );
					root.Enabled = true;
					prior.Enabled = true;
					prior.Shown = reading;
					Refresh( pool );
					var name = $"field {factor}x rotation {rotation}";
					check.True( CircuitField.Uses( root, "monitor" ), name + " mounts the field housing" );
					var label = Label( pool, root, reading );
					check.True( pool.TextFor( root ) == reading && label.IsValid(), name + " shows the preceding Text reading" );
					if ( label.IsValid() )
					{
						var front = root.WorldTransform.PointToWorld( new Vector3( bounds.Maxs.x, bounds.Center.y, bounds.Center.z + 0.55f ) );
						check.Near( front + rotation.Forward * 0.035f, label.WorldPosition, 0.001f, name + " reading centered in front of the glass" );
						var extent = label.TextScope.Measure();
						check.True( extent.x > 0 && extent.y > 0 && extent.x * label.WorldScale.y <= 39.6f * factor + 0.001f &&
							extent.y * label.WorldScale.z <= 21f * factor + 0.001f, name + " reading fits the inner glass" );
					}
					renderer.Enabled = false;
					Refresh( pool );
					check.True( pool.TextFor( root ) is null && !Label( pool, root, reading ).IsValid(),
						name + " missing housing cannot leave floating text" );
					renderer.Enabled = true;
					Refresh( pool );
					check.True( pool.TextFor( root ) == reading && Label( pool, root, reading ).IsValid(),
						name + " restores the reading before switching modes" );
					prior.Enabled = false;
					screen.Enabled = true;
					foreach ( var width in new[] { 8f, 48f, 256f } )
					{
						screen.Width = width;
						Refresh( pool );
						check.True( screen.Active && CircuitWireRegistry.Find( root.Id ) == root && renderer.Model == model,
							name + " active Pixels retains the registered housing" );
						check.True( pool.TextFor( root ) is null && !Label( pool, root, mounted.Name ).IsValid() &&
							!Label( pool, root, reading ).IsValid(), name + " no duplicate name or stale reading at width " + width );
					}
				}
			}
		}
		finally
		{
			root.Enabled = false;
			root.Destroy();
			pool.Refresh();
		}
		return check.Result();
	}

	static TextRenderer Label( CircuitLookPanels pool, GameObject root, string name ) => pool.GameObject.Children
		.Select( child => child.GetComponent<TextRenderer>( true ) )
		.FirstOrDefault( text => text.IsValid() && text.Active && text.TextScope.Text == name &&
			text.WorldPosition.Distance( root.WorldPosition ) < 36f );

	static void Refresh( CircuitLookPanels pool )
	{
		var count = CircuitWireRegistry.State().Objects.Values.Count( root => root.IsValid() );
		var slice = CircuitLookPanels.RefreshPerFrame;
		var cycle = Math.Max( 1, (count + slice - 1) / slice );
		for ( var i = 0; i < 2 * cycle; i++ ) pool.Refresh();
	}
}
