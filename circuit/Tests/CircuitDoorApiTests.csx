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
		var stock = new List<GameObject>();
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
			check.True( CircuitDoorApi.CanInstall( map ), "bare world leaf is recognized through the complete game adapter" );
			check.True( !CircuitDoorApi.Pick( map, caller, false ) && !CircuitDoorApi.Pick( map, caller, true ), "a game's door is never picked" );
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
			check.True( !CircuitDoorApi.CanInstall( prop ) && !CircuitDoorApi.Act( prop, caller, "push" ),
				"an owned frozen cube is still not a stock door" );
			foreach ( var path in new[]
			{
				"models/sbox/doors/door_a/door_a.vmdl", "models/sbox/doors/door_b/door_b.vmdl",
				"models/sbox/doors/door_b/door_b2.vmdl", "models/sbox/doors/door_metal_a/door_metal_a.vmdl",
				"models/sbox/doors/door_metal_b/door_metal_b.vmdl"
			} )
			{
				var model = Model.Load( path );
				if ( model is null || model.IsError ) return "missing stock Sandbox door " + path;
				var leaf = new GameObject( false, "circuit_test_stock_door" );
				leaf.WorldPosition = new Vector3( 3400f + stock.Count * 256f, 2048, 8300 );
				stock.Add( leaf );
				var leafProp = leaf.AddComponent<Prop>();
				leafProp.IsStatic = true;
				leafProp.Model = model;
				Ownable.Set( leaf, caller );
				leaf.Enabled = true;
				check.True( CircuitDoorApi.CanInstall( leaf ) && CircuitDoorApi.Allowed( leaf, caller, "install" ), path + " accepts the owned frozen leaf" );
			}
			var moving = new GameObject( false, "circuit_test_moving_door" );
			stock.Add( moving );
			moving.WorldPosition = new Vector3( 5400, 2048, 8300 );
			var movingProp = moving.AddComponent<Prop>();
			var swingRoot = stock[0];
			var swingModel = swingRoot.GetComponent<Prop>().Model;
			movingProp.Model = swingModel;
			movingProp.IsStatic = false;
			Ownable.Set( moving, caller );
			moving.Enabled = true;
			var propBody = moving.GetComponent<Rigidbody>( true );
			if ( !propBody.IsValid() ) propBody = moving.AddComponent<Rigidbody>();
			propBody.MotionEnabled = true;
			check.True( !CircuitDoorApi.Allowed( moving, caller, "install" ), "moving stock leaf cannot install" );

			if ( CircuitDoorApi.Body( swingRoot ) != swingModel || !CircuitSystem.CanQueryFor( caller.Id ) )
				return "stock leaf swing fixture lacks the original frozen model or query budget";
			var swing = CircuitDoorMotionHost.Swing( swingRoot, caller, 1 );
			if ( swing is null ) return "stock leaf swing fixture could not establish its clear endpoint";
			obstacle = new GameObject( false, "circuit_test_swing_obstacle" );
			obstacle.WorldPosition = swing.Pose.PointToWorld( swingModel.Bounds.Center );
			obstacle.AddComponent<BoxCollider>().Scale = Vector3.One * 6f;
			obstacle.Enabled = true;
			var before = swingRoot.WorldPosition;
			check.True( !CircuitDoorApi.Act( swingRoot, caller, "push" ) && !CircuitDoorApi.Open( swingRoot ), "occupied stock swing refused" );
			check.Near( before, swingRoot.WorldPosition, 0.001f, "blocked swing makes no partial move" );
			obstacle.Enabled = false;
			CheckSwing( check, swingRoot, caller );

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
			check.True( !CircuitDoorApi.CanInstall( block ) && !CircuitDoorApi.Act( block, caller, "push" ),
				"owned frozen blockout cannot become a hinged door" );
			check.True( !rigid.MotionEnabled && piece.Collider.Enabled, "rejection preserves the frozen blockout collider" );
		}
		finally
		{
			hooks.Supported = null;
			hooks.Allowed = null;
			hooks.Open = null;
			hooks.Locked = null;
			hooks.Act = null;
			foreach ( var leaf in stock )
				if ( leaf.IsValid() ) leaf.Destroy();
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
