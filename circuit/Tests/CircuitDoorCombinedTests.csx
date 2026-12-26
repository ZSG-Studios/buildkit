/// <summary>Exercise door authorization independently of admission, including malformed restored wires.</summary>
public static class CircuitDoorCombinedTests
{
	static CircuitWire Link( CircuitComponent source, int mode )
	{
		return new CircuitWire { Source = source, Output = "Out", Input = "Open", Format = 1, Combine = mode };
	}

	static void Pulse( CircuitComponent door )
	{
		door.Accept( "Open", CircuitValue.Of( false ) );
		door.RunEvaluate();
		door.Accept( "Open", CircuitValue.Of( true ) );
		door.RunEvaluate();
	}

	public static string Run()
	{
		var owner = Connection.Local;
		if ( !Networking.IsHost || owner == null || Connection.All.Count() != 1 ) return "requires solo host";
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var hooks = CircuitDoorApi.Host();
		var stand = new CircuitDoorHostStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			var a = rig.Spawn( "input.constant" );
			var b = rig.Spawn( "input.constant" );
			Ownable.Set( b.GameObject, owner );
			a.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( 0.0 );
			b.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( 1.0 );
			var root = rig.Object( "combined_door" );
			Ownable.Set( root, owner );
			var door = root.AddComponent<CircuitDoorDevice>();
			door.CatalogId = "control.door";
			var first = Link( a, CircuitCombine.Any );
			var second = Link( b, CircuitCombine.Any );
			door.Wires.Add( first );
			door.Wires.Add( second );
			int calls = 0;
			stand.AllowedRule = ( go, caller, action ) => go == root && caller == owner && action == "open";
			stand.ActRule = ( go, caller, action ) => { calls++; return true; };
			Pulse( door );
			check.True( calls == 0 && door.Output( "Denied" ).IsOn, "Even a low Any contributor needs ownership" );
			Ownable.Set( a.GameObject, owner );
			door.RunEvaluate();
			check.Equal( 0, calls, "Ownership change cannot replay a held edge" );
			Pulse( door );
			check.Equal( 1, calls, "Any reads the high second source" );
			first.Combine = CircuitCombine.All;
			Pulse( door );
			check.Equal( 1, calls, "Mixed modes refused" );
			second.Combine = CircuitCombine.All;
			Pulse( door );
			check.Equal( 1, calls, "All rejects stale high input with a low driver" );
			a.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( 1.0 );
			Pulse( door );
			check.Equal( 2, calls, "All authorizes both high" );
			second.Source = a;
			Pulse( door );
			check.Equal( 2, calls, "Duplicate endpoints refused" );
			second.Source = b;
			door.Wires.Clear();

			var panel = rig.Keep( new GameObject( false, "combined_fading" ) );
			panel.WorldPosition = new Vector3( 4096, -4096, 5500 );
			Ownable.Set( panel, owner );
			var prop = panel.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			var box = panel.AddComponent<BoxCollider>();
			box.Scale = prop.Model.Bounds.Size;
			var fade = panel.AddComponent<CircuitFadingDoor>();
			fade.CatalogId = "control.fading_door";
			panel.Enabled = true;
			fade.Wires.Add( first );
			fade.Wires.Add( second );
			Pulse( fade );
			check.True( fade.IsOpen && box.Tags.Has( "noclip" ), "All opens a fading door" );
			fade.Wires.Remove( second );
			fade.RunThink( 0.01f );
			fade.RunEvaluate();
			check.True( !fade.IsOpen && !box.Tags.Has( "noclip" ), "Removing a non-first trigger closes without replay" );
			first.Combine = CircuitCombine.Any;
			second.Combine = CircuitCombine.Any;
			a.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( 0.0 );
			fade.Wires.Add( second );
			Pulse( fade );
			check.True( fade.IsOpen, "Any opens on the second trigger" );
			fade.Wires[1] = Link( b, CircuitCombine.Any );
			fade.RunThink( 0.01f );
			check.True( !fade.IsOpen && !box.Tags.Has( "noclip" ), "Replacing a trigger with identical endpoints revokes the opening" );
			fade.Wires.Clear();
		}
		finally
		{
			stand.AllowedRule = null;
			stand.ActRule = null;
			hooks.Host = stand.Next;
			rig.Dispose();
		}
		return check.Result();
	}
}
