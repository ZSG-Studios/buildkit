// Local rendering lifecycle only. Reproduce the same-root component swap in CircuitEdit.
public static class CircuitScreenRetireTests
{
	public static string Run()
	{
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) return "screen retirement requires a camera";
		var pool = CircuitLookPanels.Ensure( scene );
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var candidates = new HashSet<GameObject>();
		var baseline = CircuitWireRegistry.State().Objects.Count;
		try
		{
			var view = camera.WorldRotation;
			var far = camera.WorldPosition + view.Forward * (CircuitLookPanels.Distance + 96f);
			var limit = CircuitLookPanels.RefreshPerFrame;
			for ( var i = 0; i < limit + 2; i++ )
				candidates.Add( rig.Spawn( "display.graph", far ).GameObject );

			// Observe actual iteration order. Earlier tests may have left reusable dictionary slots.
			var tail = new List<GameObject>();
			var index = 0;
			foreach ( var pair in CircuitWireRegistry.State().Objects )
			{
				if ( !pair.Value.IsValid() ) continue;
				if ( index++ >= limit && candidates.Contains( pair.Value ) ) tail.Add( pair.Value );
			}
			if ( tail.Count < 2 ) return "expected two registered screens beyond the first refresh slice";
			var root = tail[0];
			var adjacent = tail[1];
			var center = camera.WorldPosition + view.Forward * 100f;
			var facing = Rotation.LookAt( -view.Forward, view.Up );
			var pose = new Transform( center, facing );
			var old = Mount( root, pose, "73 kW\n▁▃▅█" );
			var other = Mount( adjacent, new Transform( center + view.Right * 56f, facing ), "29 kW\n█▅▃▁" );
			var passes = CircuitWireRegistry.State().Objects.Count / limit + 2;
			for ( var i = 0; i < passes * 2; i++ ) pool.Refresh();
			var holder = Reading( pool, "73 kW" );
			var neighbor = Reading( pool, "29 kW" );
			if ( !holder.IsValid() || !neighbor.IsValid() || holder == neighbor ||
				pool.TextFor( root ) != old.Shown || pool.TextFor( adjacent ) != other.Shown )
				return "two distinct active graph readings required before replacement";
			var trace = History( holder, "▁▃▅█" );
			var kept = History( neighbor, "█▅▃▁" );
			if ( !trace.IsValid() || !kept.IsValid() ) return "both graph traces must be visible before replacement";

			var id = root.Id;
			old.Enabled = false;
			old.Destroy();
			var look = CircuitLooks.Find( "display.monitor" );
			root.WorldTransform = CircuitTvSize.Place( pose, look, 1f );
			root.GetComponent<ModelRenderer>().Model = look.Model();
			var video = CircuitCatalog.Find( "display.monitor" ).Create( root );
			video.CatalogId = "display.monitor";
			if ( video is not CircuitMonitor || !video.Active || root.Id != id || CircuitWireRegistry.Find( id ) != root )
				return "expected active Video on the original registered root";
			index = 0;
			foreach ( var pair in CircuitWireRegistry.State().Objects )
			{
				if ( !pair.Value.IsValid() ) continue;
				if ( index++ >= limit ) break;
				if ( pair.Value == root || pair.Value == adjacent ) return "fixture moved into the first refresh slice";
			}

			pool.Refresh();
			check.True( pool.TextFor( root ) is null, "Video must drop old Graph text outside the visited slice" );
			check.True( !holder.IsValid() || !holder.Active, "retired reading is not visible" );
			check.True( !trace.IsValid() || (!trace.Enabled && !trace.Active), "no orphan graph trace" );
			check.True( pool.TextFor( adjacent ) == other.Shown && Reading( pool, "29 kW" ) == neighbor &&
				History( neighbor, "█▅▃▁" ) == kept, "unvisited neighbor retains the same reading and trace" );

			video.Enabled = false;
			video.Destroy();
			var graphLook = CircuitLooks.Find( "display.graph" );
			root.WorldTransform = CircuitTvSize.Place( pose, graphLook, 1f );
			root.GetComponent<ModelRenderer>().Model = graphLook.Model();
			var fresh = (CircuitMeterScreen)CircuitCatalog.Find( "display.graph" ).Create( root );
			fresh.CatalogId = "display.graph";
			fresh.Shown = "46 kW\n▅▂▇";
			check.True( fresh.Active && root.Id == id && CircuitWireRegistry.Find( id ) == root, "Graph back on same root" );
			GameObject reading = null;
			GameObject history = null;
			var visiblePasses = 0;
			// Cover the activation hold and at least one ordinary revisit, checking every intervening refresh.
			for ( var i = 0; i < passes * 2; i++ )
			{
				pool.Refresh();
				var shown = pool.TextFor( root );
				check.True( !Reading( pool, "73 kW" ).IsValid() && !pool.GameObject.Children.Any( x =>
					x.Active && History( x, "▁▃▅█" ).IsValid() ), "old reading and samples never revive " + i );
				if ( shown is null && reading is null ) continue;
				var current = Reading( pool, "46 kW" );
				var strip = current.IsValid() ? History( current, "▅▂▇" ) : null;
				check.True( shown == fresh.Shown && current.IsValid() && strip.IsValid(), "fresh Graph and samples " + i );
				if ( current.IsValid() && strip.IsValid() ) visiblePasses++;
				if ( reading is null && current.IsValid() )
				{
					reading = current;
					history = strip;
				}
				else check.True( current == reading && strip == history, "normal refresh retains new trace " + i );
			}
			check.True( visiblePasses >= 2 && reading.IsValid() && history.IsValid() && history.Active,
				"replacement Graph stays visible on the next refresh" );
			check.True( pool.TextFor( adjacent ) == other.Shown && Reading( pool, "29 kW" ) == neighbor &&
				History( neighbor, "█▅▃▁" ) == kept, "neighbor survives both swaps" );
		}
		finally
		{
			// Destroy can be deferred past the next fixture. Unregister only our own roots now.
			foreach ( var candidate in candidates )
				if ( candidate.IsValid() ) candidate.Enabled = false;
			check.Equal( baseline, CircuitWireRegistry.State().Objects.Count, "registry restored before deferred destruction" );
			rig.Dispose();
			pool.Refresh();
			check.Equal( baseline, CircuitWireRegistry.State().Objects.Count, "registry restored after cleanup" );
		}
		return check.Result();
	}

	static CircuitMeterScreen Mount( GameObject root, Transform pose, string content )
	{
		var look = CircuitLooks.Find( "display.graph" );
		root.WorldTransform = CircuitTvSize.Place( pose, look, 1f );
		root.AddComponent<ModelRenderer>().Model = look.Model();
		var graph = root.GetComponent<CircuitMeterScreen>();
		graph.Shown = content;
		return graph;
	}

	static GameObject Reading( CircuitLookPanels pool, string text ) =>
		pool.GameObject.Children.FirstOrDefault( x => x.Active && x.GetComponent<TextRenderer>()?.TextScope.Text == text );

	static GameObject History( GameObject holder, string text ) =>
		holder.Children.FirstOrDefault( x => x.Name == "circuit_graph_trace" && x.Active &&
			x.GetComponent<TextRenderer>()?.TextScope.Text == text );
}
