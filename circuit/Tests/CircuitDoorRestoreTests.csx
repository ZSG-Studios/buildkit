/// <summary>Restored door levels are not presses, including a later direct source.</summary>
public static class CircuitDoorRestoreTests
{
	static CircuitConstant Source( CircuitTestRig rig, float value )
	{
		var root = rig.Keep( new GameObject( false, "door_restore_source" ) );
		Ownable.Set( root, Connection.Local );
		var source = root.AddComponent<CircuitConstant>();
		source.CatalogId = "input.constant";
		source.Value = value;
		return source;
	}

	static CircuitWire Row( CircuitConstant source, string input, int mode = 0 ) =>
		new CircuitWire { Source = source, Output = "Out", Input = input, Format = 1, Combine = mode };

	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local == null || Connection.All.Count() != 1 ) return "requires solo host";
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var hooks = CircuitDoorApi.Host();
		var stand = new CircuitDoorHostStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			var early = Source( rig, 1 );
			var late = Source( rig, 1 );
			var zero = Source( rig, 0 );
			early.GameObject.Enabled = true;
			var root = rig.Keep( new GameObject( false, "door_restore_target" ) );
			Ownable.Set( root, Connection.Local );
			var door = root.AddComponent<CircuitDoorDevice>();
			door.CatalogId = "control.door";
			door.Wires.Add( Row( early, "Unlock" ) );
			door.Wires.Add( Row( zero, "Open", CircuitCombine.Any ) );
			door.Wires.Add( Row( late, "Open", CircuitCombine.Any ) );
			var calls = new List<string>();
			stand.AllowedRule = ( go, caller, action ) => go == root && caller == Connection.Local;
			stand.ActRule = ( go, caller, action ) => { calls.Add( action ); return true; };
			root.Enabled = true;
			check.True( door.Input( "Unlock" ).IsOn && calls.Count == 0, "established high consumed" );
			early.Value = 0;
			early.Value = 1;
			check.True( calls.Count == 1 && calls[0] == "unlock", "independent control works during staged activation" );
			CircuitSystem.Step( 0 );
			late.GameObject.Enabled = true;
			zero.GameObject.Enabled = true;
			check.True( door.Input( "Open" ).IsOn && calls.Count == 1, "late second source does not replay Open" );
			check.True( CircuitSystem.State().Entries[door].Sample is null, "zero delivery retires final wait" );
			late.Value = 0;
			zero.Value = 1;
			check.True( calls.Count == 2 && calls[1] == "open", "fresh rise after restored low" );
			var fresh = Source( rig, 1 );
			fresh.GameObject.Enabled = true;
			CircuitSystem.Step( 0 );
			check.True( rig.Wire( fresh, "Out", door, "Close" ) is null, "new high link admitted" );
			check.True( calls.Count == 3 && calls[2] == "close", "fresh link still acts" );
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
