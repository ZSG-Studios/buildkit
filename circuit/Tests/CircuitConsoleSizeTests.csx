/// <summary>Console TextSize changes the world-space text on the existing display face.</summary>
public static class CircuitConsoleSizeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "A playing camera is required";

		var pool = CircuitLookPanels.Ensure( scene );
		var rig = new CircuitTestRig();
		try
		{
			var view = camera.WorldRotation;
			var center = camera.WorldPosition + view.Forward * 100f;
			var face = Rotation.LookAt( -view.Forward, view.Up );
			var shortScreen = Spawn( check, rig, center - view.Right * 24f, face );
			var longScreen = Spawn( check, rig, center + view.Right * 24f, face );
			if ( !shortScreen.IsValid() || !longScreen.IsValid() ) return check.Result();

			const string shortLine = "QA GO";
			var longLine = new string( 'W', CircuitConsoleScreen.MaxLineLength );
			Write( rig, shortScreen, shortLine );
			Write( rig, longScreen, longLine );
			var small = Measure( check, pool, shortScreen, shortLine, 8f );
			var normal = Measure( check, pool, shortScreen, shortLine, 16f );
			var large = Measure( check, pool, shortScreen, shortLine, 32f );
			check.True( normal.x > small.x + 0.01f && normal.y > small.y + 0.01f,
				$"short line grows from 8 to 16 in world units: {small} to {normal}" );
			check.True( large.x > normal.x + 0.01f && large.y > normal.y + 0.01f,
				$"short line grows from 16 to 32 in world units: {normal} to {large}" );
			var normalAgain = Measure( check, pool, shortScreen, shortLine, 16f );
			check.Near( normal.x, normalAgain.x, 0.01f, "returning to 16 restores the same width" );
			check.Near( normal.y, normalAgain.y, 0.01f, "returning to 16 restores the same height" );

			foreach ( var size in new[] { 8f, 16f, 32f } )
				Measure( check, pool, longScreen, longLine, size );

			var history = Spawn( check, rig, center + view.Up * 30f, face );
			if ( !history.IsValid() ) return check.Result();
			history.Lines = 16;
			var tint = new Color( 0.7f, 0.3f, 0.9f, 1f );
			history.Colour = tint;
			var rows = new List<string>();
			for ( var i = 1; i <= history.Lines; i++ ) rows.Add( $"LINE {i:00}" );
			var fullHistory = string.Join( "\n", rows );
			Write( rig, history, fullHistory );
			check.Equal( 16, history.Written.Count, "full Console history" );
			check.Equal( tint, history.Colour, "explicit nonwhite Console tint" );
			Measure( check, pool, history, fullHistory, 32f );
		}
		finally
		{
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static CircuitConsoleScreen Spawn( CircuitCheck check, CircuitTestRig rig, Vector3 position, Rotation face )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "display.console_screen", Surface = new Transform( position, face )
		} );
		check.True( result.Ok && result.Object.IsValid(), "spawn a catalogue Console with a display housing" );
		if ( !result.Object.IsValid() ) return null;

		var root = rig.Keep( result.Object );
		root.Enabled = true;
		var screen = root.GetComponent<CircuitConsoleScreen>();
		check.True( screen.IsValid(), "catalogue Console component" );
		return screen;
	}

	static void Write( CircuitTestRig rig, CircuitConsoleScreen screen, string line )
	{
		rig.Feed( screen, "Text", line );
		rig.Feed( screen, "Write", true );
		rig.Feed( screen, "Write", false );
	}

	static Vector2 Measure( CircuitCheck check, CircuitLookPanels pool, CircuitConsoleScreen screen, string line, float size )
	{
		var sends = screen.Sends;
		screen.TextSize = size;
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 2;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();

		var label = $"{line.Length} characters at size {size}";
		check.Equal( line, screen.Shown, label + " published buffer preserved" );
		check.Equal( line, string.Join( "\n", screen.Written ), label + " console buffer preserved" );
		check.Equal( sends, screen.Sends, label + " does not republish text" );
		check.Equal( line, pool.TextFor( screen.GameObject ), label + " presented text preserved" );

		var look = CircuitLooks.Find( screen.CatalogId );
		var renderer = screen.GameObject.GetComponent<ModelRenderer>();
		var model = renderer.IsValid() ? renderer.Model : null;
		check.True( look is not null && model is not null && !model.IsError, label + " valid housing geometry" );
		if ( look is null || model is null || model.IsError ) return Vector2.Zero;

		var transform = screen.GameObject.WorldTransform;
		var bounds = model.Bounds;
		var z = (look.Field ? 0.55f : 2.6f) * transform.Scale.z;
		var depth = bounds.Size.x * transform.Scale.x * 0.5f + (look.Field ? 0.035f : 0.06f);
		var glass = transform.PointToWorld( bounds.Center ) + transform.Rotation.Forward * depth + transform.Rotation.Up * z;
		var width = (look.Field ? bounds.Size.y - 1.4f : 17f) * transform.Scale.y;
		var height = (look.Field ? bounds.Size.z - 2.5f : 12f) * transform.Scale.z;

		foreach ( var holder in pool.GameObject.Children )
		{
			if ( !holder.Enabled || holder.WorldPosition.Distance( glass ) > 0.015f ) continue;
			var text = holder.GetComponent<TextRenderer>();
			if ( !text.IsValid() || text.TextScope.Text != line ) continue;
			check.True( text.Billboard == TextRenderer.BillboardMode.None, label + " drawn on the glass plane" );
			check.Equal( screen.Colour == Color.White ? look.FaceColor : screen.Colour, text.TextScope.TextColor,
				label + " renderer tint" );
			var measured = text.TextScope.Measure();
			var extent = new Vector2( measured.x * holder.WorldScale.y, measured.y * holder.WorldScale.z );
			check.True( extent.x > 0 && extent.y > 0, label + " positive world extent" );
			check.True( extent.x <= width + 0.01f && extent.y <= height + 0.01f,
				$"{label} fits the glass: {extent} within {width} × {height}" );
			return extent;
		}
		check.True( false, label + " has a live text renderer at the glass" );
		return Vector2.Zero;
	}
}
