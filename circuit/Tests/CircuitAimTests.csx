/// <summary>
/// Parts on a fading door, and one part beside another: the tools pick the nearest one the player sees,
/// not the empty corner of a neighbour's collision box. Shut and open doors pick alike.
/// </summary>
public static class CircuitAimTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var passage = new CircuitPassage( "aim_test" );
		try
		{
			var at = new Vector3( 3072, -2048, 4096 );
			var go = rig.Keep( new GameObject( false, "circuit_test_aim_door" ) );
			go.WorldPosition = at;
			Ownable.Set( go, Connection.Local );
			var prop = go.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			go.AddComponent<BoxCollider>().Scale = new Vector3( 60, 120, 120 );
			go.Enabled = true;
			var door = go.AddComponent<CircuitFadingDoor>();
			door.CatalogId = "control.fading_door";

			var thruster = Place( rig, check, "physics.vector_thruster", go, at + new Vector3( 30, 0, 0 ) );
			var gate = Place( rig, check, "gate.and", go, at + new Vector3( 30, 0, -9 ) );
			// Two materials: a model whose triangles were read wrongly would have holes in its front.
			var lamp = Place( rig, check, "display.lamp", go, at + new Vector3( 30, 40, 20 ) );
			if ( thruster is null || gate is null || lamp is null ) return check.Result();

			Picks( check, thruster, gate, lamp, door, "shut" );
			passage.Pass( go );
			check.True( go.Tags.Has( "noclip" ), "the door is passable" );
			Picks( check, thruster, gate, lamp, door, "open" );
		}
		finally
		{
			passage.Block();
			rig.Dispose();
		}
		return check.Result();
	}

	static CircuitComponent Place( CircuitTestRig rig, CircuitCheck check, string id, GameObject door, Vector3 spot )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Surface = new Transform( spot, Rotation.LookAt( Vector3.Forward ) ), WeldTo = door
		} );
		check.True( result.Ok, id + " placed: " + result.Reason );
		if ( !result.Ok ) return null;
		var root = rig.Keep( result.Object );
		Ownable.Set( root, Connection.Local );
		root.Enabled = true;
		return root.GetComponent<CircuitComponent>();
	}

	static void Picks( CircuitCheck check, CircuitComponent thruster, CircuitComponent gate, CircuitComponent lamp, CircuitFadingDoor door, string state )
	{
		foreach ( var part in new[] { thruster, gate, lamp } )
		{
			var box = part.GameObject.GetComponent<BoxCollider>();
			var missed = 0;
			for ( var y = -4; y <= 4; y++ )
				for ( var z = -4; z <= 4; z++ )
				{
					var spot = part.WorldTransform.PointToWorld( box.Center + new Vector3( 0, y, z ) * 0.1f * box.Scale );
					if ( Part( CircuitAim.Run( Ray( part.Scene, spot + Vector3.Forward * 60, spot ) ) ) != part ) missed++;
				}
			check.Equal( 0, missed, $"{state}: {part.CatalogId} is picked all over its front" );
		}
		check.True( Part( CircuitAim.Run( Ray( door.Scene, door.WorldPosition + new Vector3( 90, -40, 40 ),
			door.WorldPosition + new Vector3( 0, -40, 40 ) ) ) ) == door, $"{state}: the bare door" );

		// Looking steeply down past the thruster: some rays cross only the empty part of its box.
		var empty = 0;
		var wrong = 0;
		var behind = 0;
		for ( var x = 31f; x < 42f; x += 0.5f )
			for ( var y = -4f; y <= 4f; y += 0.5f )
			{
				var target = door.WorldPosition + new Vector3( x, y, 0 );
				var trace = Ray( door.Scene, target + new Vector3( 12, 0, 24 ), target );
				if ( !CircuitAim.Empty( trace.Run() ) ) continue;
				empty++;
				var hit = CircuitAim.Run( trace );
				if ( Part( hit ) == thruster ) wrong++;
				else if ( Part( hit ) == gate || Part( hit ) == door ) behind++;
			}
		check.True( empty > 0, $"{state}: the thruster's box has empty corners" );
		check.True( behind > 0, $"{state}: what shows behind them is picked" );
		check.Equal( 0, wrong, $"{state}: the thruster is not picked through them" );
	}

	static SceneTrace Ray( Scene scene, Vector3 from, Vector3 through ) => scene.Trace.Ray( from, from + (through - from).Normal * 120f );

	static CircuitComponent Part( SceneTraceResult hit ) =>
		hit.Hit && hit.GameObject.IsValid() ? hit.GameObject.GetComponentInParent<CircuitComponent>() : null;
}
