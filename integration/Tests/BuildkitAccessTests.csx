/// <summary>Optional integration: the Circuit provider must preserve fitted-door ownership and category.</summary>
public static class BuildkitAccessTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || !player.IsValid() || player.Network.Owner != caller )
			return "Optional Access tests require a disposable solo host pawn.";
		var bridge = AccessDoorBridge.State();
		if ( bridge.Resolve is null || bridge.Locked is null || bridge.Allowed is null ||
			bridge.Unlock is null || bridge.Stamp is null )
			return "Canonical integration fixture requires the optional five-delegate Access bridge.";
		var scene = Game.ActiveScene;
		var objects = new List<GameObject>();
		try
		{
			var origin = player.EyeTransform.Position + Vector3.Up * 180f;
			var mechanical = LockedDoor( check, objects, caller, origin, "key" );
			var electronic = LockedDoor( check, objects, caller, origin + Vector3.Right * 80f, "keypad" );
			if ( !mechanical.IsValid() || !electronic.IsValid() ) return check.Result();
			var mechanicalPart = mechanical.GetComponent<CircuitDoorDevice>( true );
			var electronicPart = electronic.GetComponent<CircuitDoorDevice>( true );
			var stamp = bridge.Stamp( mechanical );
			check.True( bridge.Resolve( mechanical ) == mechanicalPart &&
				bridge.Resolve( electronic ) == electronicPart && stamp is not null &&
				bridge.Stamp( electronic ) is not null && bridge.Stamp( null ) is null,
				"installed bridge resolves exact parts and has a valid stamp only for live fitted roots" );
			mechanicalPart.Configure( "smart" );
			check.True( bridge.Resolve( mechanical ) == mechanicalPart && bridge.Stamp( mechanical ) != stamp &&
				!bridge.Locked( mechanical, false ) && bridge.Locked( mechanical, true ), "same-root hardware change invalidates the original stamp and category" );
			mechanicalPart.Configure( "key" );
			check.True( bridge.Locked( mechanical, false ) && !bridge.Locked( mechanical, true ),
				"mechanical hardware is eligible only for the lockpick" );
			check.True( bridge.Locked( electronic, true ) && !bridge.Locked( electronic, false ),
				"electronic hardware is eligible only for the hackpad" );
			check.True( !bridge.Unlock( mechanical, player.GameObject, true ) &&
				!bridge.Unlock( electronic, player.GameObject, false ) &&
				CircuitDoorApi.Locked( mechanical ) && CircuitDoorApi.Locked( electronic ),
				"using the wrong tool cannot unlock either fitted door" );
			check.True( !bridge.Unlock( mechanical, null, false ) &&
				!bridge.Unlock( electronic, null, true ) &&
				CircuitDoorApi.Locked( mechanical ) && CircuitDoorApi.Locked( electronic ),
				"missing actor preserves both locks" );

			check.True( bridge.Allowed( mechanical, player.GameObject, false ) &&
				bridge.Allowed( electronic, player.GameObject, true ) &&
				!bridge.Allowed( mechanical, null, false ), "Circuit bridge preserves owner and category permissions" );
			check.True( bridge.Unlock( mechanical, player.GameObject, false ) &&
				!CircuitDoorApi.Locked( mechanical ) && !CircuitDoorApi.Open( mechanical ) && CircuitDoorApi.Locked( electronic ),
				"authorized completed lockpick releases only the mechanical door, leaving it closed" );
			check.True( bridge.Unlock( electronic, player.GameObject, true ) &&
				!CircuitDoorApi.Locked( electronic ) && !CircuitDoorApi.Open( electronic ),
				"authorized completed hackpad releases the electronic door without opening it" );
			check.True( !bridge.Unlock( mechanical, player.GameObject, false ) &&
				!bridge.Unlock( electronic, player.GameObject, true ),
				"a completed action cannot be repeated on an already unlocked door" );
		}
		finally
		{
			foreach ( var root in objects )
				if ( root.IsValid() && !root.IsDestroyed && root.Scene == scene ) root.DestroyImmediate();
		}
		return check.Result();
	}

	static GameObject LockedDoor( BuildkitCheck check, List<GameObject> objects, Connection caller, Vector3 origin, string hardware )
	{
		var root = new GameObject( false, "circuit_test_access_" + hardware );
		objects.Add( root );
		root.WorldPosition = origin;
		var prop = root.AddComponent<Prop>();
		prop.Model = Model.Load( "models/sbox/doors/door_b/door_b.vmdl" );
		var box = root.AddComponent<BoxCollider>();
		box.Center = prop.Model.Bounds.Center;
		box.Scale = prop.Model.Bounds.Size;
		root.AddComponent<Rigidbody>().MotionEnabled = false;
		Ownable.Set( root, caller );
		root.Enabled = true;
		var door = root.AddComponent<CircuitDoorDevice>();
		door.Configure( hardware );
		if ( CircuitDoorExtension.Resolve( root )?.GameObject == root && CircuitDoorApi.Act( root, caller, "lock" ) &&
			CircuitDoorApi.Locked( root ) ) return root;
		check.True( false, hardware + " fixture locks on the exact fitted root" );
		return null;
	}

}
