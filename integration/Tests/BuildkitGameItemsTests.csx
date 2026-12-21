using System.Text.Json.Nodes;

/// <summary>Run the game profile without leaving any restrictions in the shared editor.</summary>
public static class BuildkitGameItemsTests
{
	static JsonObject Saved( string id, string type )
	{
		var part = new JsonObject();
		part["__type"] = type;
		part["CatalogId"] = id;
		part["CircuitFormat"] = BlueprintCircuitFormat.Version;
		var root = new JsonObject();
		var components = new JsonArray();
		components.Add( part );
		root["Components"] = components;
		return root;
	}

	public static string Run()
	{
		var check = new BuildkitCheck();
		var ids = new[] { "physics.hydraulic", "physics.servo", "physics.magnet",
			"physics.vector_thruster", "physics.hoverball", "physics.weight" };
		var types = new[] { "CircuitHydraulicController", "CircuitServo", "CircuitMagnet",
			"CircuitVectorThruster", "CircuitHoverball", "CircuitWeight" };
		var original = CircuitCatalog.All();
		var restore = CircuitGameItems.Restrict( ids );
		try
		{
			check.True( CircuitCatalog.All().Count == original.Count - ids.Length, "remove only the six requested parts" );
			check.True( BlueprintCircuitFormat.Check( Saved( ids[0], types[0] ) ) == 1, "independent Blueprint defaults" );
			var release = BlueprintGameItems.Restrict( ids );
			try
			{
				for ( var i = 0; i < ids.Length; i++ )
				{
					var id = ids[i];
					check.True( CircuitCatalog.Find( id ) == null && !CircuitCatalog.All().Any( e => e.Id == id ), "hidden " + id );
					var saved = Saved( id, types[i] );
					check.True( BlueprintCircuitFormat.Check( saved ) == -1, "refuse saved " + id );
					var children = new JsonArray();
					children.Add( saved );
					var parent = new JsonObject();
					parent["Children"] = children;
					check.True( BlueprintCircuitFormat.Check( parent ) == -1, "refuse nested " + id );
				}
				check.True( CircuitCatalog.Find( "physics.forcer" ) != null &&
					BlueprintCircuitFormat.Check( Saved( "physics.forcer", "CircuitForcer" ) ) == 1, "keep Forcer" );
				check.True( CircuitCatalog.Find( "physics.latch" ) != null &&
					BlueprintCircuitFormat.Check( Saved( "physics.latch", "CircuitWeldLatch" ) ) == 1, "keep Latch" );
			}
			finally { release(); }
		}
		finally { restore(); }
		check.True( CircuitCatalog.All().Count == original.Count, "catalog restored" );
		for ( var i = 0; i < ids.Length; i++ )
			check.True( CircuitCatalog.Find( ids[i] ) != null && BlueprintCircuitFormat.Check( Saved( ids[i], types[i] ) ) == 1,
				"restore " + ids[i] );
		return check.Result();
	}
}
