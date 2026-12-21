// A guest can enable the replacement before the previous component leaves the same network root.
public static class CircuitWireRegistryReplacementTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var state = CircuitWireRegistry.State();
		var count = state.Ids.Count;
		var root = new GameObject( false, "wire_test_overlap" );
		var source = new GameObject( false, "wire_test_neighbor" );
		var id = root.Id;
		var other = source.Id;
		try
		{
			var old = root.AddComponent<CircuitMeterScreen>();
			old.CatalogId = "display.graph";
			var neighbor = CircuitCatalog.Find( "gate.add" ).Create( source );
			neighbor.CatalogId = "gate.add";
			root.Enabled = true;
			source.Enabled = true;
			Registered( check, root, count + 2, "initial Graph" );
			Seed( id, other, 1 );

			var video = root.AddComponent<CircuitMonitor>();
			video.CatalogId = "display.monitor";
			check.True( old.Active && video.Active, "Graph and Video overlap" );
			Registered( check, root, count + 2, "Video replaces Graph" );
			var videoInk = Seed( id, other, 2 );
			old.Enabled = false;
			old.Destroy();
			Retained( check, root, video, videoInk, count + 2, "Graph retired" );

			var fresh = root.AddComponent<CircuitMeterScreen>();
			fresh.CatalogId = "display.graph";
			check.True( video.Active && fresh.Active && fresh != old, "Video and fresh Graph overlap" );
			Registered( check, root, count + 2, "Graph replaces Video" );
			var graphInk = Seed( id, other, 3 );
			video.Enabled = false;
			video.Destroy();
			Retained( check, root, fresh, graphInk, count + 2, "Video retired" );

			// Reverse the departure order. The old Graph still supplies the reading.
			var transient = root.AddComponent<CircuitMonitor>();
			transient.CatalogId = "display.monitor";
			check.True( fresh.Active && transient.Active, "surviving Graph overlaps transient Video" );
			Registered( check, root, count + 2, "transient Video joins Graph" );
			var survivorInk = Seed( id, other, 4 );
			Retained( check, root, transient, survivorInk, count + 2, "duplicate during overlap" );
			transient.Enabled = false;
			check.True( transient.IsValid() && !transient.Active, "late callback has a disabled live component" );
			Retained( check, root, fresh, survivorInk, count + 2, "new Video retires first" );
			CircuitWireRegistry.Register( transient );
			Retained( check, root, fresh, survivorInk, count + 2, "disabled Video cannot rejoin" );

			fresh.Enabled = false;
			Absent( check, id, "last Graph retired" );
			CircuitWireRegistry.Register( fresh );
			Absent( check, id, "disabled Graph cannot resurrect retired root" );
			Registered( check, source, count + 1, "neighbor after compaction" );
			source.Enabled = false;
			Absent( check, other, "neighbor retired" );
			check.Equal( count, state.Ids.Count, "dense list restored" );
			check.Equal( count, state.Index.Count, "index restored" );
			check.Equal( count, state.Objects.Count, "objects restored" );
		}
		finally
		{
			root.DestroyImmediate();
			source.DestroyImmediate();
		}
		return check.Result();
	}

	static CircuitWireInk Seed( Guid id, Guid other, int paint )
	{
		var ink = new CircuitWireInk();
		ink.Read( other.ToString( "N" ) + ":" + paint, true );
		CircuitWireRegistry.State().Ink[id] = ink;
		return ink;
	}

	static void Registered( CircuitCheck check, GameObject root, int count, string step )
	{
		Present( check, root, count, step );
		check.True( !CircuitWireRegistry.State().Ink.ContainsKey( root.Id ), step + " has no stale ink" );
	}

	static void Retained( CircuitCheck check, GameObject root, CircuitComponent current, CircuitWireInk ink, int count, string step )
	{
		Present( check, root, count, step );
		check.True( current.Active && CircuitWireRegistry.State().Ink.TryGetValue( root.Id, out var cached ) &&
			cached == ink, step + " preserves current ink" );
		CircuitWireRegistry.Register( current );
		Present( check, root, count, step + " repeat registration" );
		check.True( CircuitWireRegistry.State().Ink.TryGetValue( root.Id, out var repeated ) &&
			repeated == ink, step + " repeat registration preserves ink identity" );
	}

	static void Present( CircuitCheck check, GameObject root, int count, string step )
	{
		var state = CircuitWireRegistry.State();
		var id = root.Id;
		check.True( CircuitWireRegistry.Find( id ) == root, step + " resolves" );
		check.True( state.Index.TryGetValue( id, out var slot ) && slot >= 0 &&
			slot < state.Ids.Count && state.Ids[slot] == id, step + " dense index" );
		check.True( state.Ids.Count == count && state.Ids.Count( x => x == id ) == 1, step + " exactly once" );
	}

	static void Absent( CircuitCheck check, Guid id, string step )
	{
		var state = CircuitWireRegistry.State();
		check.True( CircuitWireRegistry.Find( id ) is null && !state.Objects.ContainsKey( id ) &&
			!state.Index.ContainsKey( id ) && !state.Ids.Contains( id ) && !state.Ink.ContainsKey( id ), step );
	}
}
