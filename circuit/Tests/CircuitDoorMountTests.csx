/// <summary>Fixed hardware aligns to the same free edge as the stock door hinge frame.</summary>
public static class CircuitDoorMountTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Object( "door_mount", new Vector3( 20, 40, 7500 ) );
			check.True( CircuitDoorMount.Pose( root, "smart" ).Scale.x == 0, "missing geometry" );
			var box = root.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 4, 40, 96 );
			box.Center = new Vector3( 0, -20, 48 );
			root.WorldRotation = Rotation.FromYaw( 53 );
			var frame = root.WorldTransform;
			var pose = CircuitDoorMount.Pose( root, "key" );
			check.Near( frame.PointToWorld( new Vector3( 2, -2.22f, 42 ) ), pose.Position, 0.01f,
				"key handle is 2.22 units inward from the free edge and 42 above the base" );
			check.Near( frame.Rotation.Forward, pose.Rotation.Forward, 0.001f, "outward normal follows the rotated slab" );
			check.Near( frame.Rotation.Up, pose.Rotation.Up, 0.001f, "assembly keeps slab up" );

			foreach ( var hardware in new[] { "key", "keypad", "smart" } )
			{
				var mounted = CircuitDoorMount.Pose( root, hardware );
				var inset = hardware == "key" ? 2.22f : hardware == "smart" ? 2.67f : 2.742f;
				check.Near( frame.PointToWorld( new Vector3( 2, -inset, 42 ) ), mounted.Position, 0.01f,
					hardware + " centres its own plate at the common mounting height" );
				check.Near( Vector3.One * 0.9f, mounted.Scale, 0.001f, hardware + " mount is uniformly scaled" );
				CheckEdgeGap( check, mounted, frame, hardware, false );
				CheckBack( check, root, mounted, frame, hardware, false );
				CheckAssembly( check, mounted, hardware );
			}

			box.Scale = new Vector3( 80, 8, 52 );
			box.Center = Vector3.Zero;
			root.WorldTransform = new Transform( frame.Position, Rotation.FromYaw( 28f ), new Vector3( 0.5f, 0.25f, 1f ) );
			var narrow = CircuitDoorMount.Pose( root, "smart" );
			var narrowFrame = root.WorldRotation * Rotation.FromYaw( 90f );
			check.True( narrow.Scale.x > 0 && CircuitPlacement.IsFinite( narrow.Position ), "scaled Y-thin slab gets a mount" );
			check.Near( narrowFrame.Forward, narrow.Rotation.Forward, 0.001f, "scaled Y-thin slab uses the hinge frame" );
			check.True( !CircuitDoorInstall.Valid( "bare" ) && CircuitDoorInstall.Valid( "handle" ) &&
				!CircuitDoorInstall.Valid( "unknown" ), "a plain handle installs; bare and unknown hardware cannot" );
			CheckNativeLeaf( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void CheckNativeLeaf( CircuitCheck check, CircuitTestRig rig )
	{
		var actor = Connection.Local;
		var player = Player.FindLocalPlayer();
		check.True( Networking.IsHost && actor is not null && player.IsValid(), "native door fixture requires a local host" );
		if ( !Networking.IsHost || actor is null || !player.IsValid() ) return;

		var parent = rig.Object( "door_mount_native_group", player.EyeTransform.Position + Vector3.Forward * 160f );
		parent.WorldRotation = Rotation.FromYaw( 37f );
		var leaf = new GameObject( parent, true, "door_mount_native_leaf" );
		var geometry = new GameObject( leaf, true, "door_mount_native_panel" );
		var box = geometry.AddComponent<BoxCollider>();
		box.Scale = new Vector3( 4, 40, 96 );
		box.Center = new Vector3( 0, -20, 48 );
		var door = leaf.AddComponent<Sandbox.Mapping.Door>();
		door.Mode = Sandbox.Mapping.Door.DoorMode.Rotating;
		door.IsUsable = true;
		var pivot = new GameObject( leaf, true, "door_mount_native_pivot" );
		var sibling = new GameObject( parent, true, "door_mount_native_sibling" );
		sibling.LocalPosition = Vector3.Right * 128f;
		sibling.AddComponent<Sandbox.Mapping.Door>().IsUsable = true;
		sibling.AddComponent<BoxCollider>().Scale = new Vector3( 6, 88, 128 );
		var transform = leaf.WorldTransform;

		door.Pivot = null;
		CheckNativePose( check, leaf, transform, -37.33f, "origin at +Y is the fallback hinge" );
		pivot.LocalPosition = new Vector3( 0, 0, 42f );
		door.Pivot = pivot;
		CheckNativePose( check, leaf, transform, -37.33f, "explicit +Y child pivot mounts at the -Y edge" );
		pivot.LocalPosition = new Vector3( 0, -40f, 42f );
		CheckNativePose( check, leaf, transform, -2.67f, "explicit -Y child pivot mounts at the +Y edge" );

		Ownable.Set( parent, actor );
		Ownable.Set( sibling, actor );
		check.True( CircuitDoorApi.Resolve( geometry ) == leaf && CircuitDoorApi.Resolve( sibling ) == sibling,
			"hit resolves to the exact leaf despite its owned parent and sibling" );

		var game = CircuitDoorApi.Hooks();
		var supported = game.Supported;
		var allowed = game.Allowed;
		var open = game.Open;
		var locked = game.Locked;
		var act = game.Act;
		try
		{
			game.Supported = target => target == parent || target == leaf;
			game.Allowed = ( target, who, action ) => target == parent && who == actor && action == "install";
			game.Open = target => false;
			game.Locked = target => false;
			game.Act = ( target, who, action ) => false;
			check.True( CircuitDoorApi.Allowed( parent, actor, "install" ), "parent has a positive game-authorization control" );
			check.True( CircuitDoorApi.Resolve( geometry ) == leaf && CircuitDoorApi.CanInstall( leaf ) &&
				!CircuitDoorApi.Allowed( leaf, actor, "install" ),
				"parent authorization does not transfer to the structurally eligible native leaf" );
			var result = CircuitDoorInstall.Hooks().Apply( new CircuitDoorRequest { Target = leaf, Caller = actor, Hardware = "smart" } );
			if ( result.Object.IsValid() && result.Object != leaf && result.Object != parent && result.Object != sibling )
				rig.Keep( result.Object );
			check.True( !result.Ok && result.Reason == "circuit.refuse.not_yours" && !result.Object.IsValid() &&
				!leaf.GetComponent<CircuitDoorDevice>( true ).IsValid() &&
				!parent.GetComponent<CircuitDoorDevice>( true ).IsValid() &&
				!sibling.GetComponent<CircuitDoorDevice>( true ).IsValid(),
				"exact leaf reaches the authority refusal and produces no fitting or undo marker: " + result.Reason );
			check.Near( transform.Position, leaf.WorldPosition, 0.01f, "denied install preserves the leaf position" );
			check.Near( transform.Rotation.Forward, leaf.WorldRotation.Forward, 0.001f, "denied install preserves the leaf facing" );
		}
		finally
		{
			game.Supported = supported;
			game.Allowed = allowed;
			game.Open = open;
			game.Locked = locked;
			game.Act = act;
		}
	}

	static void CheckNativePose( CircuitCheck check, GameObject leaf, Transform transform, float lateral, string label )
	{
		var pose = CircuitDoorMount.Pose( leaf, "smart" );
		check.True( pose.Scale.x > 0f, label + " has a mount" );
		var reverse = CircuitDoorMount.Reverse( leaf, pose );
		check.True( reverse == (lateral < -20f), label + " lever extends toward the hinge" );
		check.Near( Vector3.One * 0.9f, pose.Scale, 0.001f, label + " keeps the uniform mount scale" );
		CheckEdgeGap( check, pose, transform, "smart", reverse );
		CheckBack( check, leaf, pose, transform, "smart", reverse );
		check.Near( transform.PointToWorld( new Vector3( 2, lateral, 42 ) ), pose.Position, 0.01f, label );
		check.Near( transform.Rotation.Forward, pose.Rotation.Forward, 0.001f, label + " keeps the visible +X face" );
	}

	static void CheckBack( CircuitCheck check, GameObject root, Transform front, Transform frame, string hardware, bool frontReverse )
	{
		var back = CircuitDoorMount.BackPose( root, hardware );
		check.Near( front.Position - frame.Rotation.Forward * 4f, back.Position, 0.01f,
			hardware + " back snaps at the same height and edge on the other face" );
		check.Near( -front.Rotation.Forward, back.Rotation.Forward, 0.001f, hardware + " back points out of the opposite face" );
		check.Near( front.Rotation.Up, back.Rotation.Up, 0.001f, hardware + " back stays upright" );
		check.Near( front.Scale, back.Scale, 0.001f, hardware + " both faces use the same scale" );
		CheckEdgeGap( check, back, frame, hardware, !frontReverse, true );
	}

	static void CheckEdgeGap( CircuitCheck check, Transform mount, Transform frame, string hardware, bool reverse, bool back = false )
	{
		var model = CircuitDoorMount.PartModel( hardware, 0, 0, reverse );
		check.True( model is not null && !model.IsError, hardware + " has fitted geometry for the selected hinge" );
		if ( model is null || model.IsError ) return;
		var part = CircuitDoorMount.PartPose( mount, hardware, model, 0, 0, reverse );
		var centre = frame.PointToLocal( part.Position ).y;
		var edgeA = frame.PointToLocal( part.PointToWorld( new Vector3( 0f, model.Bounds.Mins.y, 0f ) ) ).y;
		var edgeB = frame.PointToLocal( part.PointToWorld( new Vector3( 0f, model.Bounds.Maxs.y, 0f ) ) ).y;
		var min = Math.Min( edgeA, edgeB );
		var max = Math.Max( edgeA, edgeB );
		var negativeEdge = reverse != back;
		check.Near( 0.6f, negativeEdge ? min + 40f : -max, 0.01f, hardware + " scaled plate sits 0.6 units inside the free edge" );
		check.Near( 4.32f, negativeEdge ? max - centre : centre - min, 0.06f, hardware + " scaled lever extends inward" );
		check.True( min > -40f && max < 0f, hardware + " remains inside the leaf edges" );
	}

	static void CheckAssembly( CircuitCheck check, Transform pose, string hardware )
	{
		var count = hardware == "keypad" ? 2 : 1;
		check.Equal( count, CircuitDoorMount.Parts( hardware ), hardware + " exact assembly count" );
		check.True( CircuitDoorMount.PartModel( hardware, count ) is null, hardware + " has no separate handle mesh" );
		var ids = hardware == "keypad" ? new[] { "door_keypad", "key_idle" } : new[] { "door_" + hardware };
		for ( var i = 0; i < ids.Length; i++ )
		{
			var model = CircuitDoorMount.PartModel( hardware, i );
			check.True( model is not null && !model.IsError && model.Name == "circuit/field/" + ids[i] + ".vmdl",
				hardware + " authored part " + ids[i] );
			if ( model is null || model.IsError ) continue;
			var part = CircuitDoorMount.PartPose( pose, hardware, model, i );
			check.True( part.Scale.x > 0f && CircuitPlacement.IsFinite( part.Position ), hardware + " physical part pose" );
			check.Near( pose.Rotation.Forward, part.Rotation.Forward, 0.001f, hardware + " part faces out" );
			check.Near( pose.Rotation.Up, part.Rotation.Up, 0.001f, hardware + " part is upright" );
			if ( i == 0 )
			{
				check.Near( Vector3.One * 0.9f, part.Scale, 0.001f, hardware + " housing uses the uniform mount scale" );
				check.Near( pose.Position, part.Position, 0.01f, hardware + " integrated lever origin is the snap centre" );
				var bounds = model.Bounds;
				check.True( bounds.Mins.y <= 0f && bounds.Maxs.y >= 0f && bounds.Mins.z <= 0f && bounds.Maxs.z >= 0f,
					hardware + " integrated mesh includes the lever centre" );
				check.Near( -0.60f, bounds.Mins.x, 0.02f, hardware + " integrated backing depth" );
				check.Near( 3.4f, bounds.Maxs.x, 0.06f, hardware + " front extent" );
				check.Near( -4.8f, bounds.Mins.y, 0.06f, hardware + " inward lever extent" );
				var outer = hardware == "key" ? 1.8f : hardware == "smart" ? 2.3f : 2.38f;
				check.Near( outer, bounds.Maxs.y, 0.06f, hardware + " outer shield extent" );
				check.Near( -1.8f, bounds.Mins.z, 0.06f, hardware + " bottom extent" );
				var top = hardware == "key" ? 6.3f : hardware == "smart" ? 8f : 8.55f;
				check.Near( top, bounds.Maxs.z, 0.06f, hardware + " top extent" );
			}
			else
			{
				var keypad = CircuitDoorMount.KeypadBody( pose, 0 );
				var expected = pose.PointToWorld( new Vector3( 0.82f, 0f, 5.15f ) );
				var scale = new Vector3( 0.9f, 0.612f, 0.612f );
				check.Near( expected, keypad.Position, 0.01f, "physical keypad uses the authored pivot" );
				check.Near( expected, part.Position, 0.01f, "idle keys use the same authored pivot" );
				check.Near( scale, keypad.Scale, 0.001f, "physical keypad scale" );
				check.Near( scale, part.Scale, 0.001f, "idle keys match the physical keypad scale" );
			}
		}
		check.True( CircuitDoorMount.ModelFor( hardware ) == CircuitDoorMount.PartModel( hardware, 0 ),
			hardware + " primary preview matches the assembly" );
		check.Equal( "#circuit.door." + hardware, CircuitDoorMount.Title( hardware ), hardware + " label" );
	}
}
