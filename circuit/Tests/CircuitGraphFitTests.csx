public static class CircuitGraphFitTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) return "Graph requires a playing camera";
		var pool = CircuitLookPanels.Ensure( scene );
		var rig = new CircuitTestRig();
		try
		{
			var view = camera.WorldRotation;
			var center = camera.WorldPosition + view.Forward * 96f;
			var face = Rotation.LookAt( -view.Forward, view.Up ) * new Angles( 0, 0, 23 ).ToRotation();
			var surface = new Transform( center, face );
			var spawn = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "display.graph", Surface = surface } );
			if ( !spawn.Ok || !spawn.Object.IsValid() ) return "Graph spawn failed";
			var root = rig.Keep( spawn.Object );
			root.Enabled = true;
			var screen = root.GetComponent<CircuitMeterScreen>();
			var look = CircuitLooks.Find( screen.CatalogId );
			var history = "▁▂▃▄▅▆▇█▁▂▃▄▅▆▇█▁▂▃▄▅▆▇█";
			GameObject trace = null;
			foreach ( var factor in new float[] { 1f, 0.5f, 2f } )
			{
				root.WorldTransform = CircuitTvSize.Place( surface, look, factor );
				var depth = (look.Field ? 1.5f : 25.5794f) * factor + (look.Field ? 0.035f : 0.06f);
				var glass = center + face.Forward * depth + face.Up * ((look.Field ? 0.55f : 2.6f) * factor);
				var width = (look.Field ? 39.6f : 17f) * factor;
				var height = (look.Field ? 21f : 12f) * factor;
				var stable = 0f;
				foreach ( var count in new int[] { 0, 1, 6, 24, 0, 24 } )
				{
					var samples = history.Substring( 0, count );
					var original = "75 kW\n" + samples;
					screen.Shown = original;
					Refresh( pool );
					check.Equal( original, screen.Shown, "unchanged screen buffer" );
					check.Equal( original, pool.TextFor( root ), "complete pooled reading" );
					var top = glass + face.Up * (height * 0.22f);
					var holder = pool.GameObject.Children.FirstOrDefault( h => h.Enabled && h.WorldPosition.Distance( top ) < 0.02f );
					if ( !holder.IsValid() ) return "Missing graph number";
					CheckBand( check, holder, "75 kW", face, width, height );
					if ( stable == 0 ) stable = holder.WorldScale.z;
					check.True( Math.Abs( stable - holder.WorldScale.z ) < 0.0001f, "number scale independent of history" );
					if ( look.Field && factor == 1f ) check.True( stable >= 0.24f, "full-size number at normal distance" );
					var strip = holder.Children.FirstOrDefault( h => h.Name == "circuit_graph_trace" && h.Enabled );
					if ( count == 0 )
					{
						check.True( !strip.IsValid(), "no stale history" );
						continue;
					}
					if ( !strip.IsValid() ) return "Missing graph samples";
					if ( trace is null ) trace = strip;
					check.True( trace == strip, "history renderer reused" );
					check.Near( glass - face.Up * (height * 0.22f), strip.WorldPosition, 0.02f, "history position" );
					CheckBand( check, strip, samples, face, width, height );
				}
			}
			screen.Shown = "MIN ≥ MAX";
			Refresh( pool );
			check.True( trace.IsValid() && !trace.Enabled, "one-line warning hides history" );
			check.Equal( screen.Shown, pool.TextFor( root ), "warning preserved" );
			screen.Shown = "0 kW\n" + history;
			Refresh( pool );
			check.True( trace.Enabled, "history reused after warning" );
			root.WorldPosition = camera.WorldPosition + view.Forward * (CircuitLookPanels.Distance + 80f);
			Refresh( pool );
			check.True( pool.TextFor( root ) is null && !trace.Enabled, "far panel and history released" );
			check.True( pool.GameObject.Children.Count <= CircuitLookPanels.MaxPanels, "bounded holder count" );
			foreach ( var slot in pool.GameObject.Children )
				check.True( slot.Children.Count <= 1, "at most one history renderer per holder" );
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
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 2;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
	}

	static void CheckBand( CircuitCheck check, GameObject holder, string expected, Rotation face, float width, float height )
	{
		var ink = holder.GetComponent<TextRenderer>();
		check.Equal( expected, ink.TextScope.Text, "untruncated band" );
		check.True( ink.Billboard == TextRenderer.BillboardMode.None, "fixed to glass" );
		check.Near( -face.Forward, holder.WorldRotation.Forward, 0.001f, "correct facing" );
		check.Near( face.Up, holder.WorldRotation.Up, 0.001f, "correct roll" );
		var extent = ink.TextScope.Measure() * holder.WorldScale.z;
		check.True( extent.x > 0 && extent.x <= width + 0.01f && extent.y > 0 && extent.y <= height * 0.40f + 0.01f, "fits band" );
	}
}
