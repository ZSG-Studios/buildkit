/// <summary>Call the published Keys provider against actual host-installed stock-door fittings.</summary>
public sealed class BuildkitDoorKeysTests
{
	static readonly BuildkitDoorKeysTests pair = new();
	GameObject group;
	Sandbox.Mapping.Door firstLeaf;
	Sandbox.Mapping.Door secondLeaf;
	GameObject pairMarker;
	Connection pairOwner;

	public static string Run()
	{
		if ( Connection.All.Count() != 1 ) return "Door Keys tests require a disposable solo host.";
		// These three real installs spend the solo fixture's spawn allowance.
		// Do not leave that charge on the next integration test.
		try { return Verify( null ); }
		finally { CircuitLimits.Spawns().Clear(); }
	}

	/// <summary>Optional entry for a private pair with a real nonowner guest.</summary>
	public static string GuestDenied()
	{
		var guest = Connection.All.FirstOrDefault( peer => !peer.IsHost );
		if ( guest is null || Connection.All.Count() != 2 ) return "Door Keys guest check requires one local guest.";
		return Verify( guest );
	}

	// Native Door.OnStart establishes Closed on a live frame. The harness calls
	// PairStart once, advances the real Play frame, then calls PairCheck.
	public static string PairStart()
	{
		var actor = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || actor is null || Connection.All.Count() != 1 ||
			!player.IsValid() || player.Network.Owner != actor || pair.group.IsValid() )
			return "Reciprocal Keys check requires idle disposable solo Play.";
		var model = Model.Load( "models/sbox/doors/door_b/door_b.vmdl" );
		if ( model is null || model.IsError ) return "Missing stock door model for the reciprocal fixture.";
		try
		{
			pair.pairOwner = actor;
			pair.group = new GameObject( false, "buildkit_test_reciprocal_keys" );
			pair.group.WorldPosition = player.EyeTransform.Position + new Vector3( 96, 0, 72 );
			pair.firstLeaf = Leaf( pair.group, "first", Vector3.Zero, model, actor );
			pair.secondLeaf = Leaf( pair.group, "second", new Vector3( 0, 84, 0 ), model, actor );
			pair.firstLeaf.LinkedDoor = pair.secondLeaf;
			pair.secondLeaf.LinkedDoor = pair.firstLeaf;
			pair.group.Enabled = true;
			return "";
		}
		catch
		{
			PairCleanup();
			throw;
		}
	}

	static Sandbox.Mapping.Door Leaf( GameObject parent, string name, Vector3 position, Model model, Connection owner )
	{
		var leaf = new GameObject( parent, true, name );
		leaf.LocalPosition = position;
		leaf.AddComponent<ModelRenderer>().Model = model;
		var box = leaf.AddComponent<BoxCollider>();
		box.Center = model.Bounds.Center;
		box.Scale = model.Bounds.Size;
		box.Static = true;
		Ownable.Set( leaf, owner );
		var door = leaf.AddComponent<Sandbox.Mapping.Door>();
		door.StartOpen = false;
		door.IsUsable = true;
		return door;
	}

	public static string PairCheck()
	{
		if ( !Networking.IsHost || Connection.All.Count() != 1 || Connection.Local != pair.pairOwner ||
			!pair.group.IsValid() || pair.group.Scene != Game.ActiveScene || !pair.firstLeaf.IsValid() || !pair.secondLeaf.IsValid() )
			return "Reciprocal Keys fixture is unavailable.";
		if ( pair.firstLeaf.State != Sandbox.Mapping.Door.DoorState.Closed ||
			pair.secondLeaf.State != Sandbox.Mapping.Door.DoorState.Closed )
			return "WAIT";
		try { return pair.VerifyPair(); }
		finally { PairCleanup(); }
	}

	public static void PairCleanup()
	{
		try
		{
			if ( pair.pairMarker.IsValid() && !pair.pairMarker.IsDestroyed && pair.pairMarker.Scene == Game.ActiveScene )
				Retire( pair.pairMarker );
		}
		finally
		{
			if ( pair.group.IsValid() && !pair.group.IsDestroyed && pair.group.Scene == Game.ActiveScene )
				pair.group.DestroyImmediate();
			pair.group = null;
			pair.firstLeaf = null;
			pair.secondLeaf = null;
			pair.pairMarker = null;
			pair.pairOwner = null;
		}
	}

	string VerifyPair()
	{
		var check = new BuildkitCheck();
		var first = firstLeaf.GameObject;
		var second = secondLeaf.GameObject;
		var keys = Game.Scripting.Globals.Get<System.Func<GameObject, Connection, bool, int>>( "buildkit.circuit.v1.keys", null );
		var install = CircuitDoorInstall.Hooks().Apply;
		if ( keys is null || install is null ) return "Missing typed Keys provider or Door install hook.";
		check.True( CircuitNativeDoor.Partner( first ) == second && CircuitNativeDoor.Partner( second ) == first,
			"native reciprocal links resolve their exact opposite leaves" );
		check.Equal( 0, keys( second, pairOwner, true ), "a bare reciprocal pair has no Circuit Keys fitting" );
		var result = install( new CircuitDoorRequest { Caller = pairOwner, Target = first, Hardware = "key" } );
		if ( result.Object.IsValid() && result.Object != first && result.Object != second ) pairMarker = result.Object;
		var device = first.GetComponent<CircuitDoorDevice>( true );
		if ( !result.Ok || !pairMarker.IsValid() || !device.IsValid() )
			return "Reciprocal host install failed: " + result.Reason;
		check.True( device.PairedLeaf == second && !second.GetComponent<CircuitDoorDevice>( true ).IsValid() &&
			CircuitNativeDoor.Fitting( first ) == device && CircuitNativeDoor.Fitting( second ) == device,
			"one fitting on the clicked leaf governs both exact leaves" );
		check.True( firstLeaf.IsLocked && secondLeaf.IsLocked && device.AutomaticLock && !device.RelockPending,
			"install locks both closed native leaves" );

		CheckPairTurn( check, keys, second, false, "unlock from the shared leaf" );
		CheckPairTurn( check, keys, second, true, "lock from the shared leaf" );
		CheckPairTurn( check, keys, first, false, "unlock from the fitted leaf" );
		CheckPairTurn( check, keys, first, true, "lock from the fitted leaf" );
		CheckPairTurn( check, keys, second, false, "unlock again from the shared leaf" );

		secondLeaf.LinkedDoor = null;
		check.True( CircuitNativeDoor.Partner( first ) == null && CircuitNativeDoor.Partner( second ) == null,
			"a one-way link is no longer a reciprocal pair" );
		check.Equal( -1, keys( first, pairOwner, true ), "the fitted leaf denies a stale reciprocal link" );
		check.Equal( -1, keys( second, pairOwner, true ),
			"the stale shared leaf explicitly blocks native fallback even with only an incoming link" );
		check.True( !firstLeaf.IsLocked && !secondLeaf.IsLocked, "stale requests leave both native latches unchanged" );
		secondLeaf.LinkedDoor = firstLeaf;
		CheckPairTurn( check, keys, second, true, "restored reciprocal link permits an independent fresh turn" );
		CheckPairTurn( check, keys, first, false, "fresh pair returns to unlocked before undo" );

		Retire( pairMarker );
		check.True( firstLeaf.IsValid() && secondLeaf.IsValid() && CircuitNativeDoor.Fitting( first ) == null &&
			CircuitNativeDoor.Fitting( second ) == null && firstLeaf.LinkedDoor == secondLeaf && secondLeaf.LinkedDoor == firstLeaf,
			"undo removes only the Circuit fitting and preserves the native pair" );
		var fresh = install( new CircuitDoorRequest { Caller = pairOwner, Target = second, Hardware = "smart" } );
		pairMarker = fresh.Object.IsValid() && fresh.Object != first && fresh.Object != second ? fresh.Object : null;
		var replacement = CircuitNativeDoor.Fitting( second );
		if ( !fresh.Ok || !pairMarker.IsValid() || !replacement.IsValid() )
			return "Fresh reciprocal install for locked undo failed: " + fresh.Reason;
		check.True( firstLeaf.IsLocked && secondLeaf.IsLocked && replacement.AutomaticLock,
			"fresh install owns the lock on both leaves" );
		Retire( pairMarker );
		check.True( firstLeaf.IsValid() && secondLeaf.IsValid() && !firstLeaf.IsLocked && !secondLeaf.IsLocked &&
			CircuitNativeDoor.Fitting( first ) == null && CircuitNativeDoor.Fitting( second ) == null &&
			firstLeaf.LinkedDoor == secondLeaf && secondLeaf.LinkedDoor == firstLeaf,
			"undo releases only the fitting lock and preserves both native leaves and links" );
		return check.Result();
	}

	void CheckPairTurn( BuildkitCheck check, System.Func<GameObject, Connection, bool, int> keys,
		GameObject hit, bool locked, string label )
	{
		check.Equal( 1, keys( hit, pairOwner, locked ), label );
		check.True( firstLeaf.IsLocked == locked && secondLeaf.IsLocked == locked &&
			firstLeaf.State == Sandbox.Mapping.Door.DoorState.Closed &&
			secondLeaf.State == Sandbox.Mapping.Door.DoorState.Closed, label + " synchronizes both latches without opening either leaf" );
	}

	static string Verify( Connection guest )
	{
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || !player.IsValid() || player.Network.Owner != caller )
			return "Door Keys tests require the host player.";
		var keys = Game.Scripting.Globals.Get<System.Func<GameObject, Connection, bool, int>>( "buildkit.circuit.v1.keys", null );
		var install = CircuitDoorInstall.Hooks().Apply;
		if ( keys is null || install is null ) return "Missing typed Keys provider or Door install hook.";
		var model = Model.Load( "models/sbox/doors/door_b/door_b.vmdl" );
		if ( model is null || model.IsError ) return "Missing authored stock door model.";

		var check = new BuildkitCheck();
		var roots = new List<GameObject>();
		var markers = new List<GameObject>();
		var scene = Game.ActiveScene;
		try
		{
			var kinds = new[] { "key", "keypad", "smart" };
			for ( var index = 0; index < kinds.Length; index++ )
			{
				var hardware = kinds[index];
				var root = new GameObject( false, "buildkit_test_door_keys_" + hardware );
				roots.Add( root );
				root.WorldPosition = player.EyeTransform.Position + new Vector3( 72f, index * 84f, 72f );
				var prop = root.AddComponent<Prop>();
				prop.Model = model;
				prop.IsStatic = true;
				Ownable.Set( root, caller );
				root.Enabled = true;
				check.Equal( 0, keys( root, caller, true ), hardware + " bare stock door has no Circuit fitting" );
				check.True( !CircuitDoorApi.Locked( root ), hardware + " bare call has no lock side effect" );

				var seconds = hardware == "keypad" ? 1 : hardware == "smart" ? 60 : 5;
				var request = new CircuitDoorRequest { Caller = caller, Target = root, Hardware = hardware, UnlockSeconds = seconds };
				if ( hardware != "key" )
				{
					foreach ( var badSeconds in new[] { 0, 61 } )
					{
						request.UnlockSeconds = badSeconds;
						var refused = install( request );
						if ( refused.Object.IsValid() && refused.Object != root ) markers.Add( refused.Object );
						check.True( !refused.Ok && !refused.Object.IsValid() &&
							!root.GetComponent<CircuitDoorDevice>( true ).IsValid() && !CircuitDoorApi.Locked( root ),
							hardware + " invalid release length leaves the stock door bare and unlocked " + badSeconds );
					}
					request.UnlockSeconds = seconds;
				}
				var installation = install( request );
				if ( installation.Object.IsValid() && installation.Object != root ) markers.Add( installation.Object );
				var fitting = root.GetComponent<CircuitDoorDevice>();
				check.True( installation.Ok && installation.Object.IsValid() && installation.Object != root &&
					fitting.IsValid() && fitting.Hardware == hardware, hardware + " real host install: " + installation.Reason );
				if ( !installation.Ok || !fitting.IsValid() ) continue;

				check.True( CircuitDoorApi.Locked( root ) && !CircuitDoorApi.Open( root ),
					hardware + " fits closed and locked" );
				check.Equal( seconds, fitting.UnlockSeconds, hardware + " keeps the accepted release length" );
				check.Equal( -1, keys( root, null, false ), hardware + " rejects missing actor" );
				check.True( CircuitDoorApi.Locked( root ), hardware + " missing actor leaves latch locked" );
				if ( guest is not null )
				{
					check.Equal( -1, keys( root, guest, false ), hardware + " guest cannot unlock the host door" );
					check.True( CircuitDoorApi.Locked( root ), hardware + " guest unlock refusal preserves latch" );
				}

				if ( hardware != "key" )
				{
					var before = Time.NowDouble;
					check.True( CircuitDoorAdapterHost.State().GrantAccess( fitting, caller ) && !CircuitDoorApi.Locked( root ) &&
						!CircuitDoorApi.Open( root ) && fitting.RelockPending && fitting.UnlockUntil >= before + seconds &&
						fitting.UnlockUntil <= Time.NowDouble + seconds, hardware + " grant starts the accepted timer without opening" );
					if ( guest is not null )
						check.True( keys( root, guest, false ) == -1 && fitting.RelockPending && fitting.UnlockUntil > before,
							hardware + " guest cannot cancel the temporary release" );
				}
				check.Equal( 1, keys( root, caller, false ), hardware + " owner explicitly unlocks the initial fitting" );
				check.True( !CircuitDoorApi.Locked( root ) && !CircuitDoorApi.Open( root ) && !fitting.RelockPending &&
					!fitting.AutomaticLock && fitting.UnlockUntil == 0, hardware + " explicit unlock clears the timer and stays unlocked" );
				check.Equal( 2, keys( root, caller, false ), hardware + " already unlocked request is reported" );
				if ( guest is not null )
				{
					check.Equal( -1, keys( root, guest, true ), hardware + " guest cannot lock the host door" );
					check.True( !CircuitDoorApi.Locked( root ), hardware + " guest lock refusal leaves latch unchanged" );
				}
				check.Equal( 1, keys( root, caller, true ), hardware + " owner locks through typed provider" );
				check.True( CircuitDoorApi.Locked( root ) && !CircuitDoorApi.Open( root ), hardware + " lock leaves the door closed" );
				check.Equal( 2, keys( root, caller, true ), hardware + " already locked request is reported, not retried through fallback" );
				if ( guest is not null )
					check.Equal( -1, keys( root, guest, true ), hardware + " guest learns nothing about an already locked door" );
				if ( guest is not null )
				{
					var automatic = fitting.AutomaticLock;
					var from = Time.NowDouble;
					check.True( !CircuitDoorApi.Pick( root, caller, true ) && !CircuitDoorApi.Pick( root, null, true ) &&
						CircuitDoorApi.Locked( root ), hardware + " nobody picks their own lock or without an actor" );
					check.True( CircuitDoorApi.Pick( root, guest, true ) && !CircuitDoorApi.Locked( root ),
						hardware + " guest picks the host's lock" );
					check.True( automatic ? fitting.RelockPending && fitting.UnlockUntil >= from + seconds : !fitting.RelockPending,
						hardware + " a picked lock is timed to relock only when it locks itself" );
					check.Equal( 1, keys( root, caller, true ), hardware + " owner locks a picked door again" );
					check.Equal( -1, keys( root, guest, false ), hardware + " guest cannot unlock the host door" );
					check.True( CircuitDoorApi.Locked( root ), hardware + " guest unlock refusal preserves latch" );
				}

				Ownable.Set( root, null );
				check.Equal( -1, keys( root, caller, false ), hardware + " former owner cannot unlock" );
				Ownable.Set( root, caller );
				check.True( CircuitDoorApi.Locked( root ), hardware + " former owner did not change the latch" );

				fitting.Enabled = false;
				check.Equal( -1, keys( root, caller, false ), hardware + " disabled fitting denies native fallback" );
				fitting.Enabled = true;
				check.True( CircuitDoorApi.Locked( root ), hardware + " inactive fitting refusal preserves latch" );
				check.Equal( 1, keys( root, caller, false ), hardware + " restored owner unlocks through typed provider" );
				check.True( !CircuitDoorApi.Locked( root ) && !CircuitDoorApi.Open( root ), hardware + " unlock leaves the door closed" );
				if ( hardware == "smart" ) CheckOpenKeys( check, keys, fitting, caller, guest );

				var retainedHit = new GameObject( true, "buildkit_test_door_keys_stale_" + hardware );
				roots.Add( retainedHit );
				retainedHit.NetworkMode = NetworkMode.Never;
				retainedHit.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
				retainedHit.AddComponent<CircuitDoorPressTarget>().Device = fitting;
				Retire( installation.Object );
				check.True( !root.GetComponent<CircuitDoorDevice>( true ).IsValid() && root.GetComponent<Prop>() == prop,
					hardware + " undo removes the exact fitting and preserves the stock leaf" );
				check.Equal( 0, keys( root, caller, true ), hardware + " retired fitting cannot receive a stale Keys action" );
				check.Equal( -1, keys( retainedHit, caller, true ), hardware + " stale press target explicitly denies fallback" );
			}
		}
		finally
		{
			foreach ( var marker in markers )
				if ( marker.IsValid() && !marker.IsDestroyed && marker.Scene == scene ) Retire( marker );
			foreach ( var root in roots )
				if ( root.IsValid() && !root.IsDestroyed && root.Scene == scene ) root.DestroyImmediate();
		}
		check.True( roots.All( root => !root.IsValid() || root.IsDestroyed ) &&
			markers.All( marker => !marker.IsValid() || marker.IsDestroyed ), "fixture roots and undo markers retired" );
		return check.Result();
	}

	static void CheckOpenKeys( BuildkitCheck check, System.Func<GameObject, Connection, bool, int> keys,
		CircuitDoorDevice fitting, Connection caller, Connection guest )
	{
		var root = fitting.GameObject;
		check.True( CircuitDoorApi.Act( root, caller, "open" ) && CircuitDoorApi.Open( root ), "open smart door before using Keys" );
		if ( guest is not null )
			check.True( keys( root, guest, true ) == -1 && !fitting.ManualLockPending, "guest Keys cannot queue a hard lock" );
		check.Equal( 1, keys( root, caller, true ), "owner Keys accepts a deferred lock on an open door" );
		check.True( CircuitDoorApi.Open( root ) && !CircuitDoorApi.Locked( root ) && fitting.ManualLockPending &&
			fitting.RelockPending && !fitting.AutomaticLock && fitting.UnlockUntil == 0,
			"Keys queues a hard lock without closing or physically locking the open leaf" );
		if ( guest is not null )
			check.True( keys( root, guest, false ) == -1 && fitting.ManualLockPending, "guest Keys cannot cancel the pending lock" );
		check.Equal( 1, keys( root, caller, false ), "owner Keys cancels the pending lock" );
		check.True( CircuitDoorApi.Open( root ) && !CircuitDoorApi.Locked( root ) &&
			!fitting.ManualLockPending && !fitting.RelockPending && fitting.UnlockUntil == 0,
			"cancelling through Keys leaves the open leaf unlocked" );
		check.True( CircuitDoorApi.Act( root, caller, "close" ) && !CircuitDoorApi.Locked( root ),
			"closing after cancellation does not lock" );
	}

	static void Retire( GameObject marker )
	{
		if ( !marker.IsValid() || marker.IsDestroyed ) return;
		var runner = CircuitTickRunner.Ensure( marker.Scene );
		marker.Destroy();
		runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { marker } } );
	}
}
