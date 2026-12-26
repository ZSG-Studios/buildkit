/// <summary>Exercise installation and the door API on the same ordinary prop root.</summary>
public static class CircuitDoorIntegrationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		var apply = CircuitDoorInstall.Hooks().Apply;
		if ( caller is null || !player.IsValid() || CircuitDoorInstall.Hooks().Host is null ) return "requires a local pawn and the host door install hook";

		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Keep( new GameObject( false, "circuit_test_hinged_door" ) );
			var origin = player.EyeTransform.Position + new Vector3( 96f, 48f, 0f );
			root.WorldTransform = new Transform( origin, Rotation.FromYaw( 25f ) );
			root.Tags.Add( "removable" );
			var prop = root.AddComponent<Prop>();
			var model = Model.Load( "models/sbox/doors/door_a/door_a.vmdl" );
			if ( model is null || model.IsError ) return "stock Door A model unavailable";
			prop.Model = model;
			prop.IsStatic = true;
			var box = root.AddComponent<BoxCollider>();
			box.Center = prop.Model.Bounds.Center;
			box.Scale = prop.Model.Bounds.Size;
			root.Enabled = true;
			var pose = root.WorldTransform;
			var request = new CircuitDoorRequest { Target = root, Caller = caller, Hardware = "smart", District = 2 };

			check.True( CircuitDoorApi.CanInstall( root ), "stock bare door geometry is recognized" );
			var arbitrary = rig.Keep( new GameObject( false, "circuit_test_non_door" ) );
			arbitrary.WorldPosition = origin + Vector3.Up * 140f;
			var panel = arbitrary.AddComponent<Prop>();
			panel.Model = Model.Cube;
			panel.IsStatic = true;
			Ownable.Set( arbitrary, caller );
			arbitrary.Enabled = true;
			check.True( !CircuitDoorApi.CanInstall( arbitrary ), "an arbitrary solid prop is not a bare door" );
			var nonDoor = new CircuitDoorRequest { Target = arbitrary, Caller = caller, Hardware = "smart", District = 2 };
			CheckRejectedInstall( check, rig, arbitrary, apply( nonDoor ), "arbitrary prop" );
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
			request.Hardware = "bare";
			CheckRejectedInstall( check, rig, root, apply( request ), "bare is not an installable handle" );
			request.Hardware = "handle";
			var plain = apply( request );
			KeepSeparate( rig, root, plain );
			var handle = root.GetComponent<CircuitDoorDevice>( true );
			check.True( plain.Ok && handle.IsValid() && handle.Hardware == "handle", "a plain handle installs" );
			if ( plain.Ok && handle.IsValid() )
			{
				check.True( !CircuitDoorApi.Locked( root ), "a plain handle leaves the door unlocked" );
				check.True( !CircuitDoorApi.Act( root, caller, "lock" ) && !CircuitDoorApi.Locked( root ), "a plain handle has no lock" );
				check.True( CircuitDoorExtension.Stamp( root ) is null, "lock tools find no lock" );
				CircuitTickRunner.Ensure( root.Scene ).OnUndone( new UndoEvent { Objects = new List<GameObject> { plain.Object } } );
				plain.Object.Destroy();
				check.True( !root.GetComponent<CircuitDoorDevice>( true ).IsValid(), "undo takes the handle off" );
			}
			request.Hardware = "smart";
			request.District = 4;
			CheckRejectedInstall( check, rig, root, apply( request ), "unknown model style" );
			request.District = 2;
			var installed = apply( request );
			KeepSeparate( rig, root, installed );
			var door = root.GetComponent<CircuitDoorDevice>( true );
			check.True( installed.Ok && door.IsValid() && door.GameObject == root, "installation attaches to the original root" );
			if ( !installed.Ok || !door.IsValid() ) return check.Result();
			check.True( installed.Object.IsValid() && installed.Object.Root != root, "undo uses a separate marker" );

			check.Equal( "control.door", door.CatalogId, "installed device identity" );
			check.True( CircuitCatalog.Find( "control.door" ) is null, "attachment is absent from the spawn catalogue" );
			check.Equal( "smart", door.Hardware, "hardware survives installation" );
			check.Equal( 2, door.District, "the selected Model style survives installation on Door A" );
			var chosenModel = CircuitDoorMount.PartModel( "smart", 0, door.District );
			check.True( chosenModel is not null && !chosenModel.IsError &&
				chosenModel.Name == CircuitDistrict.Path( "circuit/field/door_smart.vmdl", 2 ),
				"installed hardware resolves the selected authored style independently of the door model" );
			check.True( CircuitDoorApi.Supported( root ) && !CircuitDoorApi.CanInstall( root ),
				"fitted leaf stays interactive but is no longer an install target" );
			request.Hardware = "key";
			var duplicate = apply( request );
			KeepSeparate( rig, root, duplicate );
			check.True( !duplicate.Ok && !duplicate.Object.IsValid() && root.GetComponent<CircuitDoorDevice>() == door &&
				door.Hardware == "smart", "a second installation neither replaces hardware nor creates an undo marker" );
			check.True( owner.IsValid() && owner.Owner == caller && root.GetComponent<Ownable>( true ) == owner,
				"installation preserves the owner" );
			check.Near( pose.Position, root.WorldPosition, 0.001f, "installation preserves position" );
			check.Near( pose.Rotation.Forward, root.WorldRotation.Forward, 0.001f, "installation preserves closed orientation" );
			check.True( box.IsValid() && !box.Tags.Has( "noclip" ) && prop.IsStatic && prop.Model == model && CircuitDoorApi.Body( root ) == model,
				"installation preserves the frozen stock leaf and its original collider" );
			CheckAuthority( check, root, caller );
			CheckClaimedLock( check, door, caller );
			CheckStatus( check, rig, door, caller );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void CheckClaimedLock( CircuitCheck check, CircuitDoorDevice door, Connection caller )
	{
		var root = door.GameObject;
		check.True( CircuitDoorApi.Act( root, caller, "open" ) && CircuitDoorApi.Open( root ), "open stock door for game claim test" );
		var game = CircuitDoorApi.Hooks();
		var supports = game.Supported;
		var allows = game.Allowed;
		var opens = game.Open;
		var locks = game.Locked;
		var acts = game.Act;
		var commits = 0;
		try
		{
			game.Supported = candidate => candidate == root;
			game.Allowed = ( candidate, actor, action ) => false;
			game.Open = candidate => candidate == root;
			game.Locked = candidate => false;
			game.Act = ( candidate, actor, action ) => { commits++; return true; };
			check.True( !CircuitDoorApi.Act( root, caller, "lock" ) && commits == 0 &&
				!door.ManualLockPending && !door.RelockPending && door.UnlockUntil == 0,
				"game refusal prevents a local lock or pending request on an open owned leaf" );
		}
		finally
		{
			game.Supported = supports;
			game.Allowed = allows;
			game.Open = opens;
			game.Locked = locks;
			game.Act = acts;
		}
		check.True( CircuitDoorApi.Open( root ) && !CircuitDoorApi.Locked( root ) &&
			CircuitDoorApi.Act( root, caller, "close" ), "denied game action leaves the stock leaf open and unlocked" );
	}

	static void CheckAuthority( CircuitCheck check, GameObject root, Connection caller )
	{
		var fitting = root.GetComponent<CircuitDoorDevice>();
		check.True( !CircuitDoorApi.Open( root ) && CircuitDoorApi.Locked( root ) && fitting.AutomaticLock,
			"a fresh stock smart door is closed and automatically locked" );
		check.True( !CircuitDoorApi.Act( root, caller, "lock" ) && CircuitDoorApi.Locked( root ) && fitting.AutomaticLock,
			"a redundant lock keeps the automatic lock unchanged" );
		check.True( CircuitDoorApi.Act( root, caller, "unlock" ) && !CircuitDoorApi.Locked( root ) &&
			!fitting.AutomaticLock && !fitting.RelockPending, "owner explicitly clears the automatic lock" );
		check.True( !CircuitDoorApi.Allowed( root, null, "lock" ) && !CircuitDoorApi.Act( root, null, "lock" ),
			"a missing caller cannot lock the door" );
		check.True( !CircuitDoorApi.Locked( root ), "denied lock leaves status unchanged" );
		check.True( CircuitDoorApi.Allowed( root, caller, "lock" ), "owner may lock" );
		check.True( CircuitDoorApi.Act( root, caller, "lock" ) && CircuitDoorApi.Locked( root ) && !fitting.AutomaticLock,
			"owner lock changes status without making it automatic" );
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
		var root = door.GameObject;
		check.True( CircuitDoorApi.Act( root, caller, "open" ), "owner opens stock door before the authorized Wire edge" );
		rig.Feed( source, "B", false );
		rig.Feed( source, "B", true );
		check.True( CircuitDoorApi.Open( root ) && !CircuitDoorApi.Locked( root ) && !CircuitTestRig.Bool( door, "Locked" ) &&
			door.ManualLockPending && door.RelockPending && !CircuitTestRig.Bool( door, "Denied" ),
			"the same wire queues a hard lock after ownership and a new rising edge without locking open" );
		check.True( CircuitDoorApi.Act( root, caller, "close" ), "queued lock allows the owner to close the leaf" );
		rig.Run( 2, 0.02f );
		check.True( CircuitDoorApi.Locked( root ) && CircuitTestRig.Bool( door, "Locked" ) &&
			!door.ManualLockPending && !door.RelockPending && !door.AutomaticLock &&
			!CircuitDoorAdapterHost.State().GrantAccess( door, caller ), "closed Wire lock is hard and rejects credential grants" );
		check.True( door.Output( "IsOpen" ) is not null && !CircuitTestRig.Bool( door, "IsOpen" ), "the closed door publishes IsOpen=false" );
	}

	static void CheckRejectedInstall( CircuitCheck check, CircuitTestRig rig, GameObject root, CircuitHostResult result, string boundary )
	{
		KeepSeparate( rig, root, result );
		check.True( !result.Ok && !result.Object.IsValid() && !root.GetComponent<CircuitDoorDevice>( true ).IsValid(),
			boundary + " is refused without creating an attachment or undo marker" );
	}
}
