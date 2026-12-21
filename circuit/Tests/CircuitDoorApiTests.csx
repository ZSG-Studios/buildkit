/// <summary>A map game supplies authority and state, without exposing keys or PINs.</summary>
public sealed class CircuitDoorAdapterFixture
{
	public GameObject Root;
	public string Denied;
	public bool IsOpen;
	public bool IsLocked;
	public int Calls;
	public bool Supported( GameObject root ) => root == Root;
	public bool Allowed( GameObject root, Connection caller, string action )
		=> root == Root && caller == Connection.Local && action != Denied;
	public bool Open( GameObject root ) => IsOpen;
	public bool Locked( GameObject root ) => IsLocked;
	public bool Act( GameObject root, Connection caller, string action )
	{
		Calls++;
		if ( action == "lock" || action == "unlock" ) IsLocked = action == "lock";
		else IsOpen = action != "close";
		return true;
	}
}

public static class CircuitDoorApiTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 ) return "requires disposable solo host";
		var hooks = CircuitDoorApi.Hooks();
		if ( hooks.Supported is not null || hooks.Open is not null || hooks.Locked is not null ||
			hooks.Allowed is not null || hooks.Act is not null || hooks.Detach is not null ) return "requires unbound door game";
		var check = new CircuitCheck();
		GameObject map = null;
		GameObject prop = null;
		GameObject block = null;
		GameObject obstacle = null;
		try
		{
			map = new GameObject( true, "circuit_test_map_door" );
			check.True( !CircuitDoorApi.Supported( map ) && CircuitDoorApi.Locked( map ), "unclaimed map fails closed" );
			var game = new CircuitDoorAdapterFixture { Root = map };
			hooks.Supported = game.Supported;
			check.True( !CircuitDoorApi.Supported( map ) && !CircuitDoorApi.Act( map, caller, "push" ), "incomplete claim refuses" );
			hooks.Open = game.Open;
			hooks.Locked = game.Locked;
			hooks.Allowed = game.Allowed;
			hooks.Act = game.Act;
			check.True( CircuitDoorApi.Supported( map ) && CircuitDoorApi.Allowed( map, caller, "install" ), "map admission" );
			check.True( !CircuitDoorApi.Act( map, caller, "install" ) && !CircuitDoorApi.Act( map, null, "open" ) &&
				!CircuitDoorApi.Act( map, caller, "Open" ), "only known physical requests with an actor" );
			foreach ( var action in new[] { "install", "use", "open", "close", "push", "pull", "lock", "unlock" } )
			{
				game.IsOpen = action == "close";
				game.IsLocked = action == "unlock";
				game.Denied = action;
				check.True( !CircuitDoorApi.Allowed( map, caller, action ) && !CircuitDoorApi.Act( map, caller, action ),
					"independent map denial " + action );
			}
			game.IsLocked = false;
			game.Denied = "open";
			check.True( !CircuitDoorApi.Act( map, caller, "use" ) && game.Calls == 0, "use cannot bypass open policy" );
			game.Denied = null;
			check.True( CircuitDoorApi.Act( map, caller, "lock" ) && CircuitDoorApi.Locked( map ), "game owns lock" );
			check.True( !CircuitDoorApi.Act( map, caller, "push" ) && !CircuitDoorApi.Act( map, caller, "pull" ), "locked map" );
			check.True( CircuitDoorApi.Act( map, caller, "unlock" ) && CircuitDoorApi.Act( map, caller, "use" ) &&
				CircuitDoorApi.Open( map ) && !CircuitDoorApi.Detach( map ), "open map cannot detach" );
			check.True( CircuitDoorApi.Act( map, caller, "close" ) && CircuitDoorApi.Detach( map ) && game.Calls == 4 &&
				!map.GetComponent<CircuitDoorMotion>( true ).IsValid(), "map actions dispatched once without local motion" );

			prop = new GameObject( false, "circuit_test_swing_prop" );
			prop.WorldPosition = new Vector3( 1200, 2048, 8300 );
			var body = prop.AddComponent<Prop>();
			body.IsStatic = true;
			body.Model = Model.Cube;
			prop.Enabled = true;
			check.True( !CircuitDoorApi.Act( prop, caller, "push" ), "unowned prop refuses" );
			Ownable.Set( prop, caller );
			CheckSwing( check, prop, caller );

			block = new GameObject( false, "circuit_test_swing_builder" );
			block.WorldPosition = new Vector3( 2200, 2048, 8300 );
			var piece = block.AddComponent<BuilderProp>();
			piece.Shape = BuilderCatalog.Shape.Box;
			piece.Size = new Vector3( 8, 48, 96 );
			piece.Renderer = block.AddComponent<ModelRenderer>();
			piece.Collider = block.AddComponent<ModelCollider>();
			piece.Rebuild();
			var rigid = block.AddComponent<Rigidbody>();
			rigid.MotionEnabled = false;
			block.Enabled = true;
			Ownable.Set( block, caller );
			obstacle = new GameObject( false, "circuit_test_swing_obstacle" );
			obstacle.WorldPosition = block.WorldTransform.PointToWorld( piece.Renderer.Model.Bounds.Center ) + new Vector3( -16, -8, 0 );
			obstacle.AddComponent<BoxCollider>().Scale = Vector3.One * 6f;
			obstacle.Enabled = true;
			var before = block.WorldPosition;
			check.True( !CircuitDoorApi.Act( block, caller, "push" ) && !CircuitDoorApi.Open( block ), "occupied swing refused" );
			check.Near( before, block.WorldPosition, 0.001f, "no partial move" );
			obstacle.Enabled = false;
			CheckSwing( check, block, caller );
			check.True( !rigid.MotionEnabled && piece.Collider.Enabled, "frozen body and collider preserved" );
		}
		finally
		{
			hooks.Supported = null;
			hooks.Allowed = null;
			hooks.Open = null;
			hooks.Locked = null;
			hooks.Act = null;
			if ( obstacle.IsValid() ) obstacle.Destroy();
			if ( block.IsValid() ) block.Destroy();
			if ( prop.IsValid() ) prop.Destroy();
			if ( map.IsValid() ) map.Destroy();
		}
		return check.Result();
	}

	static void CheckSwing( CircuitCheck check, GameObject root, Connection caller )
	{
		var before = root.WorldTransform;
		check.True( CircuitDoorApi.Allowed( root, caller, "install" ), "owned admission" );
		check.True( CircuitDoorApi.Act( root, caller, "lock" ) && !CircuitDoorApi.Act( root, caller, "use" ) &&
			CircuitDoorApi.Act( root, caller, "unlock" ), "local lock guard" );
		foreach ( var action in new[] { "push", "pull" } )
		{
			check.True( CircuitDoorApi.Act( root, caller, action ) && CircuitDoorApi.Open( root ), action );
			var expected = before.Rotation * Rotation.FromYaw( action == "push" ? 90f : -90f );
			check.Near( expected.Forward, root.WorldRotation.Forward, 0.001f, "signed quarter turn" );
			check.True( !CircuitDoorApi.Detach( root ) && !CircuitDoorApi.Act( root, caller, "lock" ), "open interlock" );
			check.True( CircuitDoorApi.Act( root, caller, "close" ) && !CircuitDoorApi.Open( root ), "close" );
			check.Near( before.Position, root.WorldPosition, 0.005f, "pivot returns" );
			check.Near( before.Rotation.Forward, root.WorldRotation.Forward, 0.001f, "orientation returns" );
			check.Near( before.Scale, root.WorldScale, 0.001f, "scale preserved" );
		}
		check.True( CircuitDoorApi.Detach( root ) && CircuitDoorTarget.OwnedBy( root, caller.Id ), "closed detach preserves prop" );
	}
}
