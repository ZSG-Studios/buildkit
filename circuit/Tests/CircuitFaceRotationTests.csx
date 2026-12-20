/// <summary>
/// Inspect the pooled world text at oblique angles on either side of the camera.
/// A camera billboard can put the end of the line inside the screen housing.
/// </summary>
public static class CircuitFaceRotationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var scene = Game.ActiveScene;
		var pool = CircuitLookPanels.Ensure( scene );
		var camera = scene.Camera;
		var eye = camera.WorldPosition;
		var view = camera.WorldRotation;
		var centre = eye + view.Forward * 70.5f + view.Up * 3;
		var face = Rotation.LookAt( -view.Forward, view.Up );
		try
		{
			var text = (CircuitTextScreen)rig.Spawn( "display.text_screen", centre - view.Right * 28 );
			var console = (CircuitConsoleScreen)rig.Spawn( "display.console_screen", centre + view.Right * 28 );
			text.GameObject.WorldRotation = face;
			console.GameObject.WorldRotation = face * new Angles( 0, 0, 25 ).ToRotation();
			text.Shown = "L > R";
			console.Shown = "01 READY\n02 GO >";
			Refresh( pool );
			CheckFace( check, pool, text );
			var renderer = CheckFace( check, pool, console );
			if ( renderer.IsValid() )
			{
				// Keep the same owner in range while its pooled renderer changes roles.
				console.Shown = "";
				Refresh( pool );
				check.Equal( "Console", pool.TextFor( console.GameObject ), "empty console shows its name" );
				check.True( renderer.GameObject.Enabled && renderer.Billboard == TextRenderer.BillboardMode.Always,
					"the same console renderer returns to a camera-facing name" );
				console.Shown = "READY";
				Refresh( pool );
				check.True( CheckFace( check, pool, console ) == renderer, "the name slot returns to upright face content" );
			}
		}
		finally
		{
			rig.Dispose();
			pool.Refresh();
		}

		return check.Result();
	}

	static void Refresh( CircuitLookPanels pool )
	{
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
	}

	static TextRenderer CheckFace( CircuitCheck check, CircuitLookPanels pool, CircuitScreen screen )
	{
		var go = screen.GameObject;
		var rotation = go.WorldRotation;
		var look = CircuitLooks.Find( screen.CatalogId );
		var centre = go.WorldPosition + rotation.Forward * (look.Size.y * 0.5f + 0.5f);
		check.Equal( screen.Shown, pool.TextFor( go ), $"{look.Name} has its complete line content" );
		foreach ( var holder in pool.GameObject.Children )
		{
			if ( !holder.Enabled || holder.WorldPosition.Distance( centre ) > 0.01f ) continue;
			var renderer = holder.Components.Get<TextRenderer>( FindMode.EverythingInSelf );
			if ( !renderer.IsValid() ) continue;
			check.True( renderer.Billboard == TextRenderer.BillboardMode.None, $"{look.Name} content stays in the face plane" );
			check.Near( -rotation.Forward, holder.WorldRotation.Forward, 0.001f, $"{look.Name} text faces the viewer" );
			check.Near( rotation.Up, holder.WorldRotation.Up, 0.001f, $"{look.Name} text follows housing roll" );
			return renderer;
		}

		check.True( false, $"no active text renderer at the {look.Name} face" );
		return null;
	}
}
