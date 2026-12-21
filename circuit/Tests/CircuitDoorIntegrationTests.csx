/// <summary>Exercise installation and the door API on the same ordinary prop root.</summary>
public static class CircuitDoorIntegrationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		var apply = CircuitDoorInstall.Hooks().Apply;
		if ( caller is null || !player.IsValid() || apply is null ) return "requires a local pawn and the host door install hook";

		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Keep( new GameObject( false, "circuit_test_hinged_door" ) );
			var origin = player.EyeTransform.Position + new Vector3( 96f, 48f, 0f );
			root.WorldTransform = new Transform( origin, Rotation.FromYaw( 25f ) );
			root.Tags.Add( "removable" );
			var prop = root.AddComponent<Prop>();
			prop.Model = Model.Cube;
			var box = root.AddComponent<BoxCollider>();
			box.Center = prop.Model.Bounds.Center;
			box.Scale = prop.Model.Bounds.Size;
			var body = root.AddComponent<Rigidbody>();
			body.MotionEnabled = false;
			root.Enabled = true;
			var pose = root.WorldTransform;
			var request = new CircuitDoorRequest { Target = root, Caller = caller, Hardware = "smart", Height = 0f, Offset = 0f, Side = 1 };

			check.True( CircuitDoorApi.Supported( root ), "an ordinary solid prop is a supported base" );
			check.True( !CircuitDoorApi.Allowed( root, caller, "install" ), "an unowned prop denies install" );
			var denied = apply( request );
			KeepSeparate( rig, root, denied );
			check.Equal( "circuit.refuse.not_yours", denied.Reason, "unowned installation reaches the ownership check" );
			check.True( !denied.Ok && !denied.Object.IsValid() && !root.GetComponent<CircuitDoorDevice>( true ).IsValid(),
				"unowned installation creates neither an attachment nor an undo object" );

			Ownable.Set( root, caller );
			var owner = root.GetComponent<Ownable>( true );
			check.True( CircuitDoorApi.Allowed( root, caller, "install" ), "the owner can install" );
			request.Caller = null;
			var anonymous = apply( request );
			KeepSeparate( rig, root, anonymous );
			check.True( !anonymous.Ok && !root.GetComponent<CircuitDoorDevice>( true ).IsValid(), "installation requires a caller" );
			request.Caller = caller;
			request.Hardware = "unknown";
			CheckRejectedInstall( check, rig, root, apply( request ), "unknown hardware" );
			request.Hardware = "smart";
			request.Side = 0;
			CheckRejectedInstall( check, rig, root, apply( request ), "invalid side" );
			request.Side = 1;
			request.Height = float.NaN;
			CheckRejectedInstall( check, rig, root, apply( request ), "nonfinite height" );
			request.Height = 0f;
			request.Offset = -513f;
			CheckRejectedInstall( check, rig, root, apply( request ), "offset outside the hard limit" );
			request.Offset = 0f;
			var installed = apply( request );
			KeepSeparate( rig, root, installed );
			var door = root.GetComponent<CircuitDoorDevice>( true );
			check.True( installed.Ok && door.IsValid() && door.GameObject == root, "installation attaches to the original root" );
			if ( !installed.Ok || !door.IsValid() ) return check.Result();
			check.True( installed.Object.IsValid() && installed.Object.Root != root, "undo uses a separate marker" );

			check.Equal( "control.door", door.CatalogId, "installed device identity" );
			check.True( CircuitCatalog.Find( "control.door" ) is null, "attachment is absent from the spawn catalogue" );
			check.Equal( "smart", door.Hardware, "hardware survives installation" );
			check.Near( 0f, door.Height, 0.001f, "center height survives installation" );
			check.Near( 0f, door.Offset, 0.001f, "center offset survives installation" );
			check.Equal( 1, door.Side, "mount side survives installation" );
			check.True( owner.IsValid() && owner.Owner == caller && root.GetComponent<Ownable>( true ) == owner,
				"installation preserves the owner" );
			check.Near( pose.Position, root.WorldPosition, 0.001f, "installation preserves position" );
			check.Near( pose.Rotation.Forward, root.WorldRotation.Forward, 0.001f, "installation preserves closed orientation" );
			check.True( box.Enabled && body.IsValid() && prop.Model == Model.Cube, "installation preserves the solid prop" );
			CheckAuthority( check, root, caller );
			CheckStatus( check, rig, door, caller );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void CheckAuthority( CircuitCheck check, GameObject root, Connection caller )
	{
		check.True( !CircuitDoorApi.Open( root ) && !CircuitDoorApi.Locked( root ), "a fresh door is closed and unlocked" );
		check.True( !CircuitDoorApi.Allowed( root, null, "lock" ) && !CircuitDoorApi.Act( root, null, "lock" ),
			"a missing caller cannot lock the door" );
		check.True( !CircuitDoorApi.Locked( root ), "denied lock leaves status unchanged" );
		check.True( CircuitDoorApi.Allowed( root, caller, "lock" ), "owner may lock" );
		check.True( CircuitDoorApi.Act( root, caller, "lock" ) && CircuitDoorApi.Locked( root ), "owner lock changes status" );
		check.True( !CircuitDoorApi.Act( root, null, "unlock" ) && CircuitDoorApi.Locked( root ), "missing caller cannot unlock" );
		check.True( !CircuitDoorApi.Act( root, caller, "open" ) && !CircuitDoorApi.Open( root ), "locked door stays closed" );
		check.True( CircuitDoorApi.Act( root, caller, "unlock" ) && !CircuitDoorApi.Locked( root ), "owner can unlock" );
	}

	static void KeepSeparate( CircuitTestRig rig, GameObject root, CircuitHostResult result )
	{
		if ( result.Object.IsValid() && result.Object.Root != root ) rig.Keep( result.Object );
	}

	static void CheckStatus( CircuitCheck check, CircuitTestRig rig, CircuitDoorDevice door, Connection caller )
	{
		var source = rig.Spawn( "gate.and", door.WorldPosition + new Vector3( 0f, 64f, 0f ) );
		rig.Feed( source, "A", true );
		check.True( rig.Wire( source, "Out", door, "Lock" ) is null, "a live wire feeds the lock input" );
		rig.Feed( source, "B", true );
		check.True( CircuitTestRig.Bool( source ), "the unowned source reached a high output" );
		check.True( CircuitTestRig.Bool( door, "Denied" ) && !CircuitTestRig.Bool( door, "Locked" ) &&
			!CircuitDoorApi.Locked( door.GameObject ), "unowned source is denied and leaves the door unlocked" );
		Ownable.Set( source.GameObject, caller );
		rig.Feed( source, "B", false );
		rig.Feed( source, "B", true );
		check.True( CircuitDoorApi.Locked( door.GameObject ) && CircuitTestRig.Bool( door, "Locked" ) &&
			!CircuitTestRig.Bool( door, "Denied" ), "the same wire can lock after ownership and a new rising edge" );
		check.True( door.Output( "IsOpen" ) is not null && !CircuitTestRig.Bool( door, "IsOpen" ), "the closed door publishes IsOpen=false" );
	}

	static void CheckRejectedInstall( CircuitCheck check, CircuitTestRig rig, GameObject root, CircuitHostResult result, string boundary )
	{
		KeepSeparate( rig, root, result );
		check.True( !result.Ok && !result.Object.IsValid() && !root.GetComponent<CircuitDoorDevice>( true ).IsValid(),
			boundary + " is refused without creating an attachment or undo marker" );
	}
}
