public static class CircuitNativeDoorTests
{
	// Host-side policy and installation with two real connections. No RPC impersonation
	// or policy overrides. Only the disposable group is added to the loaded map.
	public static string RunPeer()
	{
		var host = Connection.Local;
		if ( !Networking.IsHost || host is null || !host.IsHost || Connection.All.Count() != 2 )
			return "requires a private host and one guest";
		var guest = Connection.All.FirstOrDefault( x => !x.IsHost );
		if ( !Live( host ) || !Live( guest ) || host.Id == guest.Id ) return "requires two distinct active owned pawns";
		var map = Game.ActiveScene.GetAllComponents<MapInstance>().FirstOrDefault( x => x.Active && x.IsLoaded );
		if ( !map.IsValid() ) return "requires loaded MapInstance";
		var apply = CircuitDoorInstall.Hooks().Apply;
		if ( CircuitDoorInstall.Hooks().Host is null ) return "requires host installation hook";
		var a = Player.FindForConnection( host ).EyeTransform.Position;
		var b = Player.FindForConnection( guest ).EyeTransform.Position;
		var center = (a + b) * 0.5f + Vector3.Up * 160f;
		if ( a.Distance( center ) > 800f || b.Distance( center ) > 800f ) return "bring both pawns within fixture reach";

		var check = new CircuitCheck();
		var group = new GameObject( map.GameObject, true, "circuit_test_peer_map" );
		var panel = new GameObject( false, "circuit_test_peer_panel" );
		var markers = new List<GameObject>();
		try
		{
			var leaf = new GameObject( group, false, "circuit_test_peer_leaf" );
			leaf.WorldPosition = center;
			leaf.AddComponent<BoxCollider>().Scale = new Vector3( 2f, 36f, 84f );
			var native = leaf.AddComponent<Sandbox.Mapping.Door>();
			native.IsUsable = true;
			native.StartOpen = false;
			leaf.Enabled = true;
			check.True( !CircuitNativeDoor.LocalMap( leaf, guest ), "ordinary child cannot acquire map authority" );
			group.Flags |= GameObjectFlags.NotSaved;
			var networkOwner = leaf.Network.Owner;
			check.True( CircuitNativeDoor.LocalMap( leaf, guest ) && CircuitNativeDoor.LocalMap( leaf, host ) &&
				CircuitDoorApi.Allowed( leaf, guest, "install" ) && CircuitDoorApi.Allowed( leaf, host, "install" ),
				"either active player can fit the unclaimed map leaf first" );
			var first = apply( new CircuitDoorRequest { Target = leaf, Caller = guest, Hardware = "key" } );
			KeepMarker( markers, first );
			var device = leaf.GetComponent<CircuitDoorDevice>();
			if ( !first.Ok || !device.IsValid() || !markers.Contains( first.Object ) )
				return "guest installation failed or missing separate undo marker " + first.Reason;
			check.True( device.MapInstaller == guest.Id && device.Owner is null &&
				!leaf.GetComponent<Ownable>( true ).IsValid() && leaf.Network.Owner == networkOwner,
				"guest installation records the installer without claiming the map leaf" );
			var second = apply( new CircuitDoorRequest { Target = leaf, Caller = host, Hardware = "smart" } );
			KeepMarker( markers, second );
			check.True( !second.Ok && !second.Object.IsValid() && leaf.GetComponent<CircuitDoorDevice>() == device &&
				device.Hardware == "key" && device.MapInstaller == guest.Id, "second installer cannot replace the fitting" );
			check.True( CircuitNativeDoor.LocalMap( leaf, host ) && CircuitNativeDoor.LocalMap( leaf, guest ),
				"public map eligibility survives the installation" );
			CheckRights( check, leaf, guest, host, "map" );
			check.True( !leaf.GetComponent<Ownable>( true ).IsValid() && leaf.Network.Owner == networkOwner &&
				device.MapInstaller == guest.Id && native.IsUsable, "public use preserves installer and native state" );

			var model = Model.Load( "models/sbox/doors/door_a/door_a.vmdl" );
			if ( model is null || model.IsError ) return "stock Door A unavailable";
			panel.WorldPosition = center + Vector3.Right * 144f;
			var prop = panel.AddComponent<Prop>();
			prop.Model = model;
			prop.IsStatic = true;
			var box = panel.AddComponent<BoxCollider>();
			box.Center = model.Bounds.Center;
			box.Scale = model.Bounds.Size;
			Ownable.Set( panel, host );
			panel.Enabled = true;
			var owner = panel.GetComponent<Ownable>();
			var refused = apply( new CircuitDoorRequest { Target = panel, Caller = guest, Hardware = "key" } );
			KeepMarker( markers, refused );
			check.True( !refused.Ok && !refused.Object.IsValid() && CircuitDoorApi.CanInstall( panel ),
				"public use does not grant guest installation on a player prop" );
			var fitted = apply( new CircuitDoorRequest { Target = panel, Caller = host, Hardware = "key" } );
			KeepMarker( markers, fitted );
			if ( !fitted.Ok || !markers.Contains( fitted.Object ) ) return "owner panel installation failed " + fitted.Reason;
			CheckRights( check, panel, host, guest, "stock prop" );
			check.True( owner.IsValid() && panel.GetComponent<Ownable>() == owner && owner.Owner == host,
				"public use preserves prop ownership" );
		}
		finally
		{
			foreach ( var marker in markers )
				if ( marker.IsValid() ) marker.DestroyImmediate();
			if ( panel.IsValid() ) panel.DestroyImmediate();
			if ( group.IsValid() ) group.DestroyImmediate();
		}
		check.True( !group.IsValid() && !panel.IsValid() && !markers.Any( x => x.IsValid() ), "peer fixtures retired" );
		return check.Result();
	}

	public static bool Live( Connection who )
	{
		if ( who is null || who.Id == Guid.Empty || Connection.Find( who.Id ) != who ) return false;
		var pawn = Player.FindForConnection( who );
		return pawn.IsValid() && pawn.Active && pawn.Health >= 1 && pawn.Scene == Game.ActiveScene && pawn.Network.Owner == who &&
			!pawn.GameObject.IsDestroyed && CircuitChipSystem.PlayerObject( who ) == pawn.GameObject;
	}

	public static void KeepMarker( List<GameObject> markers, CircuitHostResult result )
	{
		if ( result.Object.IsValid() && result.Object.GetComponent<CircuitHardwareUndo>( true ).IsValid() &&
			!markers.Contains( result.Object ) ) markers.Add( result.Object );
	}

	static void CheckRights( CircuitCheck check, GameObject root, Connection installer, Connection visitor, string label )
	{
		var adapter = CircuitDoorAdapterHost.State();
		var device = root.GetComponent<CircuitDoorDevice>();
		check.True( adapter.CanConfigure( device, installer ) && !adapter.CanConfigure( device, visitor ),
			label + " installer alone can configure" );
		var native = root.GetComponent<Sandbox.Mapping.Door>();
		if ( native.IsValid() && native.State == Sandbox.Mapping.Door.DoorState.Open )
		{
			check.True( device.RelockPending && !native.IsLocked, "open native install schedules lock after closure" );
			check.True( !CircuitDoorApi.Act( root, visitor, "unlock" ) && device.RelockPending &&
				CircuitDoorApi.Act( root, installer, "unlock" ) && !native.IsLocked && !device.RelockPending,
				"only the installer can cancel the open map leaf's pending lock" );
			check.True( CircuitDoorApi.Allowed( root, visitor, "use" ) && CircuitDoorApi.Act( root, visitor, "close" ) &&
				(native.State == Sandbox.Mapping.Door.DoorState.Closing || native.State == Sandbox.Mapping.Door.DoorState.Closed),
				"public close on unlocked native leaf" );
			return;
		}
		check.True( CircuitDoorApi.Locked( root ) && device.AutomaticLock && !device.RelockPending,
			label + " closed install locks automatically" );
		check.True( !CircuitDoorApi.Act( root, visitor, "unlock" ) && !CircuitDoorApi.Act( root, installer, "lock" ) &&
			CircuitDoorApi.Locked( root ) && device.AutomaticLock, label + " redundant lock retains automatic semantics" );
		check.True( CircuitDoorApi.Act( root, installer, "unlock" ) && !device.AutomaticLock && !device.RelockPending,
			label + " explicit installer unlock clears automatic locking" );
		check.True( !CircuitDoorApi.Act( root, visitor, "lock" ) && CircuitDoorApi.Act( root, installer, "lock" ) &&
			CircuitDoorApi.Locked( root ), label + " installer alone can lock" );
		if ( !native.IsValid() )
			check.True( !CircuitDoorAdapterHost.State().TryPress( root, visitor, "use" ), "locked stock panel refuses guest press" );
		check.True( !CircuitDoorApi.Act( root, visitor, "use" ) && !CircuitDoorApi.Act( root, visitor, "unlock" ) &&
			CircuitDoorApi.Locked( root ) && CircuitDoorApi.Act( root, installer, "unlock" ), label + " locked door stays private" );
		if ( !native.IsValid() )
		{
			foreach ( var verb in new[] { "use", "open", "push", "pull" } )
				check.True( !CircuitDoorApi.Allowed( root, visitor, verb ) && !CircuitDoorApi.Act( root, visitor, verb ),
					"guest wire cannot " + verb + " stock panel" );
			check.True( adapter.TryPress( root, visitor, "use" ) && CircuitDoorApi.Open( root ), "guest press opens stock panel" );
			check.True( !CircuitDoorApi.Allowed( root, visitor, "close" ) && !CircuitDoorApi.Act( root, visitor, "close" ),
				"guest wire cannot close stock panel" );
			check.True( adapter.TryPress( root, visitor, "close" ) && !CircuitDoorApi.Open( root ), "guest press closes stock panel" );
			return;
		}
		foreach ( var verb in new[] { "use", "open", "push", "pull" } )
			check.True( CircuitDoorApi.Allowed( root, visitor, verb ), label + " public " + verb );
		check.True( CircuitDoorApi.Act( root, visitor, "use" ) && CircuitDoorApi.Open( root ), label + " public use opens" );
	}

	// Exercise the map loader hierarchy using disposable children of a real loaded map.

	// Run in a fresh solo Sandbox session loading the Flatgrass map scene directly,
	// without the editor MapInstance wrapper. Only the temporary negative control is changed.
	public static string RunDirectMap()
	{
		var scene = Game.ActiveScene;
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 ||
			scene.Source is not SceneFile file || file.ResourcePath != "maps/flatgrass/flatgrass.scene" ||
			scene.GetAllComponents<MapInstance>().Any() ) return "requires direct solo Flatgrass";
		var doors = scene.GetAllComponents<Sandbox.Mapping.Door>().ToArray();
		if ( doors.Length != 2 ) return "expected two active Flatgrass doors";
		var check = new CircuitCheck();
		foreach ( var door in doors )
		{
			var leaf = door.GameObject;
			check.True( CircuitNativeDoor.LocalMap( leaf, caller ) && CircuitDoorApi.CanInstall( leaf ) &&
				CircuitDoorApi.Allowed( leaf, caller, "install" ), "direct scene door " + leaf.Name );
			check.True( !CircuitNativeDoor.LocalMap( leaf.Parent, caller ), "no group authority" );
			var copy = new GameObject( leaf.Parent, true, leaf.Name );
			try
			{
				copy.AddComponent<Sandbox.Mapping.Door>().IsUsable = true;
				check.True( CircuitNativeDoor.Supported( copy ) && !CircuitNativeDoor.LocalMap( copy, caller ) &&
					!CircuitDoorApi.CanInstall( copy ), "same-name runtime sibling is not a map door" );
			}
			finally { copy.DestroyImmediate(); }
		}
		return check.Result();
	}

	public static string RunMap()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || !caller.IsHost ) return "requires local host";
		var map = Game.ActiveScene.GetAllComponents<MapInstance>().FirstOrDefault( x => x.Active && x.IsLoaded );
		if ( !map.IsValid() ) return "requires loaded MapInstance";
		var check = new CircuitCheck();
		var group = new GameObject( map.GameObject, true, "circuit_test_map_group" );
		var hooks = CircuitDoorApi.Hooks();
		var previous = hooks.Supported;
		try
		{
			var leaf = new GameObject( group, true, "native_test_leaf" );
			var door = leaf.AddComponent<Sandbox.Mapping.Door>();
			var local = CircuitNativeDoor.Adapter();
			check.True( !local.Supported( leaf ), "ordinary runtime child" );
			group.Flags |= GameObjectFlags.NotSaved;
			check.True( !CircuitNativeDoor.LocalMap( map.GameObject, caller ) && !CircuitNativeDoor.LocalMap( group, caller ), "no map or group authority" );
			check.True( !CircuitNativeDoor.LocalMap( leaf, null ), "missing caller" );
			hooks.Supported = go => go == group;
			check.True( !local.Allowed( leaf, caller, "use" ), "game owns enclosing door" );
			hooks.Supported = go => go == leaf;
			check.True( !local.Allowed( leaf, caller, "use" ), "game owns exact leaf" );
			hooks.Supported = go => false;
			check.True( CircuitNativeDoor.LocalMap( leaf, caller ) && local.Allowed( leaf, caller, "use" ), "unclaimed local map leaf" );
			check.True( !leaf.GetComponent<Ownable>( true ).IsValid(), "no ownership assigned" );
			door.IsLocked = true;
			check.True( !local.Allowed( leaf, caller, "install" ), "locked leaf" );
			door.IsLocked = false;
			Ownable.Set( group, caller );
			check.True( !local.Allowed( leaf, caller, "use" ), "parent ownership cannot grant map access" );
			return check.Result();
		}
		finally
		{
			hooks.Supported = previous;
			if ( group.IsValid() ) group.DestroyImmediate();
		}
	}

	// Call across natural host frames until no longer WAIT. CleanupPair also
	// handles interruption by the harness without touching the player's undo.
	static readonly CircuitNativePairFixture pair = new();

	public static string RunPair()
	{
		var result = "";
		try
		{
			result = pair.Step();
			return result;
		}
		finally
		{
			if ( result != "WAIT" ) CleanupPair();
		}
	}

	public static void CleanupPair() => pair.Cleanup();

	sealed class CircuitNativePairFixture
	{
		readonly List<GameObject> markers = new();
		GameObject group;
		Sandbox.Mapping.Door left, right, extra;
		CircuitDoorDevice device;
		Connection owner;
		int phase, frames;
		double deadline;

		public void Cleanup()
		{
			foreach ( var marker in markers )
				if ( marker.IsValid() ) marker.DestroyImmediate();
			markers.Clear();
			if ( group.IsValid() ) group.DestroyImmediate();
			group = null;
			left = right = extra = null;
			device = null;
			owner = null;
			phase = frames = 0;
		}

		Sandbox.Mapping.Door Leaf( string name, Vector3 point )
		{
			var root = new GameObject( group, true, name );
			root.WorldPosition = point;
			root.AddComponent<BoxCollider>().Scale = new Vector3( 2f, 36f, 84f );
			var door = root.AddComponent<Sandbox.Mapping.Door>();
			door.StartOpen = false;
			door.IsUsable = true;
			Ownable.Set( root, owner );
			return door;
		}

		bool Both( Sandbox.Mapping.Door.DoorState state ) => left.State == state && right.State == state;
		bool BothLocked() => left.IsLocked && right.IsLocked;

		public string Step()
		{
			if ( !Networking.IsHost || !CircuitNativeDoorTests.Live( Connection.Local ) ) return "native pair requires live host pawn";
			if ( phase == 0 )
			{
				owner = Connection.Local;
				var center = Player.FindForConnection( owner ).EyeTransform.Position + Vector3.Up * 240f;
				group = new GameObject( false, "circuit_test_double_doors" );
				group.WorldPosition = center;
				left = Leaf( "left", center - Vector3.Right * 19f );
				right = Leaf( "right", center + Vector3.Right * 19f );
				extra = Leaf( "spare", center + Vector3.Right * 120f );
				left.LinkedDoor = right;
				right.LinkedDoor = left;
				group.Enabled = true;
				phase = 1;
				return "WAIT";
			}
			if ( owner != Connection.Local || !group.IsValid() || group.Scene != Game.ActiveScene ||
				!left.IsValid() || !right.IsValid() || !extra.IsValid() ) return "native pair fixture changed";
			if ( ++frames > 300 ) return $"native pair timeout {phase} {left.State}/{right.State}";
			var a = left.GameObject;
			var b = right.GameObject;
			if ( left.LinkedDoor != right || right.LinkedDoor != left ) return "reciprocal link lost";
			if ( phase == 1 )
			{
				if ( Both( Sandbox.Mapping.Door.DoorState.Open ) && frames == 1 ) left.Close();
				if ( !Both( Sandbox.Mapping.Door.DoorState.Closed ) ) return "WAIT";
				if ( CircuitNativeDoor.Partner( a ) != b || CircuitNativeDoor.Partner( b ) != a )
					return "reciprocal link does not resolve both ways";
				var apply = CircuitDoorInstall.Hooks().Apply;
				if ( CircuitDoorInstall.Hooks().Host is null ) return "missing door install hook";
				right.IsLocked = true;
				var prelocked = apply( new CircuitDoorRequest { Target = a, Caller = owner, Hardware = "keypad" } );
				CircuitNativeDoorTests.KeepMarker( markers, prelocked );
				if ( prelocked.Ok || prelocked.Object.IsValid() || left.IsLocked || !right.IsLocked ||
					CircuitNativeDoor.Fitting( a ).IsValid() || CircuitNativeDoor.Fitting( b ).IsValid() )
					return "a prelocked peer did not refuse installation without changes";
				right.IsLocked = false;
				var first = apply( new CircuitDoorRequest { Target = a, Caller = owner, Hardware = "keypad", UnlockSeconds = 1 } );
				CircuitNativeDoorTests.KeepMarker( markers, first );
				device = a.GetComponent<CircuitDoorDevice>();
				if ( !first.Ok || !markers.Contains( first.Object ) || !device.IsValid() || device.PairedLeaf != b ||
					b.GetComponent<CircuitDoorDevice>( true ).IsValid() || CircuitNativeDoor.Fitting( a ) != device ||
					CircuitNativeDoor.Fitting( b ) != device ) return "single pair fitting failed " + first.Reason;
				var second = apply( new CircuitDoorRequest { Target = b, Caller = owner, Hardware = "smart" } );
				CircuitNativeDoorTests.KeepMarker( markers, second );
				if ( second.Ok || second.Object.IsValid() || b.GetComponent<CircuitDoorDevice>( true ).IsValid() ||
					device.Hardware != "keypad" ) return "opposite leaf accepted duplicate hardware";
				if ( !BothLocked() || !device.AutomaticLock || device.RelockPending ||
					CircuitDoorApi.Act( a, owner, "open" ) || !Both( Sandbox.Mapping.Door.DoorState.Closed ) )
					return "closed installation did not secure both leaves";
				var guest = Connection.All.FirstOrDefault( x => !x.IsHost );
				if ( CircuitNativeDoorTests.Live( guest ) )
				{
					Ownable.Set( b, guest );
					if ( !b.GetComponent<Ownable>().IsValid() || b.GetComponent<Ownable>().Owner != guest ||
						CircuitDoorApi.Act( a, owner, "unlock" ) || CircuitDoorApi.Act( b, guest, "unlock" ) ||
						!BothLocked() ) return "mixed-owner pair failed authority isolation";
					Ownable.Set( b, owner );
				}
				extra.LinkedDoor = right;
				if ( CircuitDoorApi.Act( a, owner, "unlock" ) || !BothLocked() || extra.IsLocked )
					return "third incoming link permitted pair mutation";
				extra.LinkedDoor = null;
				right.LinkedDoor = null;
				left.LinkedDoor = extra;
				extra.LinkedDoor = left;
				if ( CircuitDoorApi.Act( a, owner, "unlock" ) || !BothLocked() || extra.IsLocked ||
					device.PairedLeaf != b ) return "stale fitting silently rebound to replacement leaf";
				extra.LinkedDoor = null;
				left.LinkedDoor = right;
				right.LinkedDoor = left;
				var adapter = CircuitDoorAdapterHost.State();
				var before = Time.NowDouble;
				if ( device.UnlockSeconds != 1 || !adapter.CanConfigure( device, owner ) ||
					!adapter.GrantAccess( device, owner ) || !GrantedClosed() ||
					device.UnlockUntil < before + 1 || device.UnlockUntil > Time.NowDouble + 1 )
					return "keypad grant did not leave both leaves closed with the one-second release";
				deadline = device.UnlockUntil;
				if ( !adapter.GrantAccess( device, owner ) || device.UnlockUntil != deadline || !GrantedClosed() )
					return "repeated authorization extended the release or moved a leaf";
				phase = 2;
				frames = 0;
				return "WAIT";
			}
			if ( !device.IsValid() || device.PairedLeaf != b || CircuitNativeDoor.Fitting( b ) != device ||
				extra.IsLocked || extra.State != Sandbox.Mapping.Door.DoorState.Closed )
				return "pair identity changed or unrelated leaf affected";
			if ( phase == 2 )
			{
				if ( !Both( Sandbox.Mapping.Door.DoorState.Closed ) ) return "keypad grant moved a leaf without manual use";
				if ( Time.NowDouble < deadline )
					return GrantedClosed() ? "WAIT" : "unused release ended before its deadline";
				if ( device.RelockPending )
					return CircuitDoorApi.Act( a, owner, "use" ) ? "an expired release still let the handle open" : "WAIT";
				if ( !BothLocked() || !device.AutomaticLock || device.UnlockUntil != 0 )
					return "unused grant did not relock both stationary leaves";
				if ( !GrantAndUse( a ) ) return "a fresh keypad grant could not be used at the handle";
				phase = 3;
				frames = 0;
				return "WAIT";
			}
			if ( phase == 3 )
			{
				if ( left.IsLocked || right.IsLocked || !device.RelockPending ) return "keypad opening lost its temporary release";
				if ( !Both( Sandbox.Mapping.Door.DoorState.Open ) ) return "WAIT";
				if ( device.UnlockUntil != 0 || !CircuitDoorApi.Act( b, owner, "use" ) )
					return "opening did not consume the deadline or the opposite handle could not close the pair";
				phase = 4;
				frames = 0;
				return "WAIT";
			}
			if ( phase == 4 )
			{
				if ( left.IsLocked != right.IsLocked ) return "relock changed only one leaf";
				if ( !Both( Sandbox.Mapping.Door.DoorState.Closed ) )
					return BothLocked() || !device.RelockPending ? "relock completed before both leaves closed" : "WAIT";
				if ( device.RelockPending ) return "WAIT";
				if ( !BothLocked() || !device.AutomaticLock || device.UnlockUntil != 0 )
					return "keypad closure did not restore both automatic locks";
				if ( !GrantAndUse( b ) ) return "a fresh keypad grant could not be used from the opposite handle";
				phase = 5;
				frames = 0;
				return "WAIT";
			}
			if ( phase == 5 )
			{
				if ( !Both( Sandbox.Mapping.Door.DoorState.Open ) ) return "WAIT";
				if ( left.IsLocked || right.IsLocked || !device.RelockPending ||
					!CircuitDoorApi.Act( b, owner, "unlock" ) || device.RelockPending || device.AutomaticLock || device.UnlockUntil != 0 ||
					!CircuitDoorApi.Act( a, owner, "use" ) )
					return "explicit unlock did not cancel pending relock on the open pair";
				phase = 6;
				frames = 0;
				return "WAIT";
			}
			if ( phase >= 7 ) return CheckManualLock( a, b );
			if ( !Both( Sandbox.Mapping.Door.DoorState.Closed ) ) return "WAIT";
			if ( left.IsLocked || right.IsLocked || device.RelockPending ) return "explicitly unlocked pair relocked";
			if ( !CircuitDoorApi.Act( b, owner, "lock" ) || !BothLocked() || device.AutomaticLock ||
				CircuitDoorAdapterHost.State().GrantAccess( device, owner ) || !BothLocked() || device.RelockPending )
				return "verified keypad use bypassed a deliberate hard lock";
			if ( !CircuitDoorApi.Act( a, owner, "unlock" ) || left.IsLocked || right.IsLocked ||
				!CircuitDoorAdapterHost.State().GrantAccess( device, owner ) || device.RelockPending ||
				device.UnlockUntil != 0 || !Both( Sandbox.Mapping.Door.DoorState.Closed ) )
				return "keypad use did not preserve the intentionally unlocked state";
			left.Speed = 240;
			right.Speed = 60;
			if ( !CircuitDoorApi.Act( a, owner, "use" ) || Both( Sandbox.Mapping.Door.DoorState.Open ) ||
				!CircuitDoorApi.Act( b, owner, "lock" ) || !ManualPending() )
				return "lock request while opening did not queue an unlocked hard lock";
			if ( !CircuitDoorApi.Act( a, owner, "unlock" ) || device.ManualLockPending || device.RelockPending ||
				left.IsLocked || right.IsLocked ) return "explicit unlock did not cancel during opening";
			phase = 7;
			frames = 0;
			return "WAIT";
		}

		string CheckManualLock( GameObject a, GameObject b )
		{
			if ( phase == 7 )
			{
				if ( !Both( Sandbox.Mapping.Door.DoorState.Open ) ) return "WAIT";
				var guest = Connection.All.FirstOrDefault( x => !x.IsHost );
				if ( CircuitDoorApi.Act( b, null, "lock" ) || device.ManualLockPending ||
					(CircuitNativeDoorTests.Live( guest ) && CircuitDoorApi.Act( b, guest, "lock" )) )
					return "unauthorized request queued a lock on the open pair";
				if ( !CircuitDoorApi.Act( b, owner, "lock" ) || !ManualPending() ||
					!Both( Sandbox.Mapping.Door.DoorState.Open ) || !CircuitDoorApi.Act( a, owner, "use" ) || !ManualPending() )
					return "owner lock request moved or locked the open pair, or prevented manual closure";
				phase = 8;
				frames = 0;
				return "WAIT";
			}
			if ( phase == 8 )
			{
				if ( Both( Sandbox.Mapping.Door.DoorState.Closed ) ) return "fixture missed the mixed closing state";
				if ( !ManualPending() ) return "lock committed before both native leaves were closed";
				if ( left.State != Sandbox.Mapping.Door.DoorState.Closed || right.State != Sandbox.Mapping.Door.DoorState.Closing )
					return "WAIT";
				if ( !CircuitDoorApi.Act( a, owner, "unlock" ) || device.ManualLockPending || device.RelockPending ||
					left.IsLocked || right.IsLocked ) return "explicit unlock did not cancel during mixed closing";
				if ( !CircuitDoorApi.Act( b, owner, "lock" ) || !ManualPending() )
					return "fresh hard lock request was refused during mixed closing";
				phase = 9;
				frames = 0;
				return "WAIT";
			}
			if ( !Both( Sandbox.Mapping.Door.DoorState.Closed ) )
				return ManualPending() ? "WAIT" : "one closed leaf acquired the lock before its partner";
			if ( device.RelockPending ) return "WAIT";
			if ( !BothLocked() || device.AutomaticLock || device.ManualLockPending || device.UnlockUntil != 0 ||
				CircuitDoorAdapterHost.State().GrantAccess( device, owner ) || !BothLocked() )
				return "deferred hard lock did not persist after closure or was bypassed by keypad authorization";
			if ( !CircuitDoorApi.Act( b, owner, "unlock" ) || left.IsLocked || right.IsLocked )
				return "explicit owner unlock did not release the completed pair lock";
			return a.GetComponent<Ownable>()?.Owner == owner && b.GetComponent<Ownable>()?.Owner == owner
				? "" : "native pair ownership changed";
		}

		bool ManualPending() => !left.IsLocked && !right.IsLocked && device.ManualLockPending &&
			device.RelockPending && !device.AutomaticLock && device.UnlockUntil == 0;

		bool GrantedClosed() => Both( Sandbox.Mapping.Door.DoorState.Closed ) &&
			!left.IsLocked && !right.IsLocked && device.RelockPending;

		bool GrantAndUse( GameObject leaf )
		{
			var adapter = CircuitDoorAdapterHost.State();
			return adapter.GrantAccess( device, owner ) && GrantedClosed() && device.UnlockUntil > Time.NowDouble &&
				CircuitDoorApi.Act( leaf, owner, "use" ) && CircuitDoorApi.Open( leaf );
		}
	}

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || !caller.IsHost ) return "requires local host";
		var check = new CircuitCheck();
		var map = new GameObject( true, "circuit_test_native_map" );
		try
		{
			map.WorldPosition = new Vector3( 0, 0, 8700 );
			var leaf = new GameObject( map, true, "native_leaf" );
			var hit = new GameObject( leaf, true, "native_hit" );
			var sibling = new GameObject( map, true, "native_sibling" );
			var door = leaf.AddComponent<Sandbox.Mapping.Door>();
			var other = sibling.AddComponent<Sandbox.Mapping.Door>();
			var adapter = CircuitNativeDoor.Adapter();
			check.Equal( leaf, CircuitNativeDoor.Resolve( hit ), "collider resolves to exact leaf" );
			check.Equal( leaf, CircuitDoorTool.DoorHit( map, hit ), "shared physics body resolves the hit door" );
			check.Equal( sibling, CircuitDoorTool.DoorHit( map, sibling ), "second collider selects its own leaf" );
			check.Equal( sibling, CircuitDoorTool.DoorHit( sibling, hit ), "never replace another door" );
			check.Equal( map, CircuitDoorTool.DoorHit( map, map ), "scenery cannot select a door" );
			check.Equal( sibling, CircuitNativeDoor.Resolve( sibling ), "independent sibling" );
			check.Equal( null, CircuitNativeDoor.Resolve( map ), "map cannot stand in for a leaf" );
			check.True( CircuitNativeDoor.Supported( leaf ), "structurally eligible for a game claim" );
			check.True( !adapter.Supported( leaf ) && !adapter.Allowed( leaf, caller, "install" ), "anonymous map leaf" );
			Ownable.Set( map, caller );
			check.True( !adapter.Supported( leaf ), "parent ownership insufficient" );
			Ownable.Set( leaf, caller );
			check.True( adapter.Supported( leaf ) && adapter.Allowed( leaf, caller, "use" ), "owned leaf" );
			check.True( !adapter.Allowed( leaf, null, "use" ) && !adapter.Allowed( leaf, caller, "unknown" ), "invalid request" );
			door.IsUsable = false;
			check.True( CircuitNativeDoor.Resolve( hit ) == leaf && !adapter.Supported( leaf ), "disabled use cannot fall back to map" );
			door.IsUsable = true;
			door.LinkedDoor = other;
			check.True( !adapter.Supported( leaf ), "outgoing link" );
			door.LinkedDoor = null;
			other.LinkedDoor = door;
			check.True( !CircuitNativeDoor.CheckLinks( leaf ) && !adapter.Act( leaf, caller, "use" ), "incoming link rechecked at dispatch" );
			door.LinkedDoor = other;
			check.True( !adapter.Allowed( leaf, caller, "install" ) && !adapter.Act( leaf, caller, "lock" ) &&
				!door.IsLocked && !other.IsLocked, "owned and unowned leaves cannot form an authorized pair" );
			Ownable.Set( sibling, caller );
			var third = new GameObject( map, true, "native_extra_incoming" ).AddComponent<Sandbox.Mapping.Door>();
			third.LinkedDoor = other;
			check.True( !CircuitNativeDoor.CheckLinks( leaf ) && !adapter.Act( leaf, caller, "use" ),
				"extra incoming link on opposite leaf prevents dispatch" );
			third.LinkedDoor = null;
			door.LinkedDoor = null;
			other.LinkedDoor = null;
			door.IsLocked = true;
			check.True( adapter.Locked( leaf ) && !adapter.Allowed( leaf, caller, "install" ), "locked install refused" );
			Ownable.Set( leaf, null );
			check.True( !adapter.Act( leaf, caller, "unlock" ) && door.IsLocked, "ownership revoked" );
			Ownable.Set( leaf, caller );
			check.True( adapter.Act( leaf, caller, "unlock" ) && !door.IsLocked, "native lock changed" );
			var before = door.State;
			check.True( adapter.Act( leaf, caller, "use" ) && door.State != before, "native motion started" );
			check.True( !adapter.Allowed( leaf, caller, "use" ) && !adapter.Detach( leaf ), "busy leaf" );
			check.True( door.IsUsable && !leaf.GetComponent<CircuitDoorMotion>( true ).IsValid(), "native use and motion retained" );
			hit.AddComponent<CircuitKeypad>( false );
			check.True( !adapter.Supported( leaf ), "competing hardware on child" );
			return check.Result();
		}
		finally
		{
			if ( map.IsValid() ) map.DestroyImmediate();
		}
	}
}
