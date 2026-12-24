/// <summary>Verify the current Screen housing at each size, including the stock harness mount.</summary>
public static class CircuitTextFaceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) return "A playing camera is required";
		var pool = CircuitLookPanels.Ensure( scene );
		var rig = new CircuitTestRig();
		GameObject root = null;
		try
		{
			var view = camera.WorldRotation;
			var centre = camera.WorldPosition + view.Forward * 100f;
			var face = Rotation.LookAt( -view.Forward, view.Up ) * new Angles( 0, 0, 27 ).ToRotation();
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = Connection.Local, Entry = "display.text_screen", Surface = new Transform( centre, face )
			} );
			if ( !result.Ok || !result.Object.IsValid() ) return "Text screen spawn failed";
			root = rig.Keep( result.Object );
			root.Enabled = true;
			var screen = root.GetComponent<CircuitTextScreen>();
			var model = root.GetComponent<ModelRenderer>().Model;
			var look = CircuitLooks.Find( screen.CatalogId );
			check.True( model == look.Model(), "active catalogue housing" );
			if ( look.Field )
			{
				check.True( CircuitField.Uses( root, "monitor" ), "shared Screen model" );
				check.Near( new Vector3( 1.5f, 41f, 23.5f ), model.Bounds.Size, 0.01f, "screen casing" );
			}
			foreach ( var factor in new float[] { 1f, 0.5f, 2f } )
			{
				root.WorldTransform = CircuitTvSize.Place( new Transform( centre, face ), look, factor );
				var depth = (look.Field ? 1.5f : 25.5794f) * factor + (look.Field ? 0.035f : 0.06f);
				var glass = centre + face.Forward * depth + face.Up * ((look.Field ? 0.55f : 2.6f) * factor);
				Exercise( check, pool, screen, glass, (look.Field ? 39.6f : 17f) * factor, (look.Field ? 21f : 12f) * factor );
			}
			check.True( pool.ShownCount <= CircuitLookPanels.MaxPanels, "uses existing slots" );
		}
		finally
		{
			// This fixture sits in the player aim ray. Retire its physics before the next test in this frame.
			if ( root.IsValid() ) root.DestroyImmediate();
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static void Exercise( CircuitCheck check, CircuitLookPanels pool, CircuitTextScreen screen, Vector3 centre, float width, float height )
	{
		screen.Colour = Color.Red;
		var small = 0f;
		var wide = "WWWWWWWWWWWWWWWWWWWW";
		var sample = wide + wide + wide + wide;
		foreach ( var content in new string[] { "", "7", "7", "READY", "01 READY\n02 GO >", sample, "1\n2\n3\n4\n5\n6\n7\n8\n9\n10\n11\n12\n13\n14\n15\n16", "" } )
		{
			screen.TextSize = content == "7" && small == 0 ? 4f : 64f;
			screen.Shown = content;
			var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 2;
			for ( var i = 0; i < passes; i++ ) pool.Refresh();
			var expected = content == "" ? "Text Screen" : content;
			check.Equal( content, screen.Shown, "does not rewrite the buffer" );
			check.Equal( expected, pool.TextFor( screen.GameObject ), "all characters preserved" );
			var found = false;
			foreach ( var holder in pool.GameObject.Children )
			{
				if ( !holder.Enabled || holder.WorldPosition.Distance( centre ) > 0.015f ) continue;
				var text = holder.GetComponent<TextRenderer>();
				if ( !text.IsValid() || text.TextScope.Text != expected ) continue;
				found = true;
				check.True( text.Billboard == TextRenderer.BillboardMode.None, "flush with glass" );
				check.Near( screen.WorldRotation.Up, holder.WorldRotation.Up, 0.001f, "follows roll" );
				check.Near( -screen.WorldRotation.Forward, holder.WorldRotation.Forward, 0.001f, "front plane" );
				check.Equal( content == "" ? Color.White : Color.Red, text.TextScope.TextColor, "live colour and idle white" );
				var measure = text.TextScope.Measure();
				var scale = holder.WorldScale.z;
				if ( content == "7" )
				{
					if ( small == 0 ) small = measure.y * scale;
					else check.True( measure.y * scale > small, "text size affects visible height" );
				}
				check.True( scale > 0 && measure.x > 0 && measure.y > 0, "visible text" );
				check.True( measure.x * scale <= width + 0.01f && measure.y * scale <= height + 0.01f, "fits glass" );
				break;
			}
			check.True( found, $"text holder at {centre} for {expected.Length} characters" );
		}
	}
}
