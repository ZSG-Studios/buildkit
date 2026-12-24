/// <summary>Only a lock written by this fitting may be released during hardware removal.</summary>
public static class CircuitManualRemoveTests
{
	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		var caller = Connection.Local;
		if ( !Networking.IsHost || !player.IsValid() || caller is null ) return "manual removal requires a host player";
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var host = CircuitDoorApi.Host();
		var real = host.Host;
		var stand = new CircuitDoorHostStand { Next = real };
		host.Host = stand;
		var game = CircuitDoorApi.Hooks();
		var supported = game.Supported;
		try
		{
			var root = rig.Keep( new GameObject( false, "circuit_manual_remove" ) );
			root.WorldPosition = player.EyeTransform.Position + Vector3.Up * 480f;
			root.Tags.Add( "removable" );
			var prop = root.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Load( "models/sbox/doors/door_a/door_a.vmdl" );
			if ( prop.Model is null || prop.Model.IsError ) return "missing stock door";
			var box = root.AddComponent<BoxCollider>();
			box.Center = prop.Model.Bounds.Center;
			box.Scale = prop.Model.Bounds.Size;
			var owner = Ownable.Set( root, caller );
			root.Enabled = true;
			var result = CircuitDoorInstall.Hooks().Apply( new CircuitDoorRequest
			{
				Target = root, Hardware = "keypad", Caller = caller
			} );
			if ( !result.Ok || !result.Object.IsValid() || result.Object == root ) return "install " + result.Reason;
			var marker = rig.Keep( result.Object );
			var device = root.GetComponent<CircuitDoorDevice>();
			var motion = root.GetComponent<CircuitDoorMotion>();
			if ( !device.IsValid() || !motion.IsValid() || !motion.Secured || !device.AutomaticLock )
				return "fresh fitting not secured";
			var receipt = new CircuitDoorReceipt( device, caller.Id );
			var attempts = 0;
			stand.DetachRule = candidate =>
			{
				if ( candidate != root ) return real.Detach( candidate );
				if ( !motion.Secured ) attempts++;
				return false;
			};
			receipt.TryUndo();
			check.True( attempts == 1 && motion.Secured && device.AutomaticLock, "failed detach restores automatic lock" );
			if ( !CircuitDoorApi.Act( root, caller, "unlock" ) ) return "automatic unlock failed";
			motion.Secured = true;
			receipt.TryUndo();
			check.True( motion.Secured && attempts == 1 && device.Active, "external lock never released" );
			motion.Secured = false;
			if ( !CircuitDoorApi.Act( root, caller, "lock" ) ) return "manual lock failed";
			receipt.TryUndo();
			check.True( attempts == 2 && motion.Secured && !device.AutomaticLock && !device.RelockPending,
				"failed detach restores a hard lock without granting keypad access" );
			stand.DetachRule = null;
			game.Supported = candidate => candidate == root;
			receipt.TryUndo();
			game.Supported = supported;
			check.True( motion.Secured && device.Active, "game claim protects a previously local lock" );
			Ownable.Set( root, null );
			receipt.TryUndo();
			check.True( motion.Secured && device.Active, "owner loss blocks release" );
			Ownable.Set( root, caller );
			var runner = CircuitTickRunner.Ensure( root.Scene );
			marker.Destroy();
			runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { marker } } );
			check.True( !root.GetComponent<CircuitDoorDevice>( true ).IsValid() &&
				!root.GetComponent<CircuitDoorMotion>( true ).IsValid() && root.GetComponent<Prop>() == prop &&
				owner.Owner == caller && box.Active && CircuitDoorApi.CanInstall( root ),
				"manual lock undo leaves the same bare owned door" );
			return check.Result();
		}
		finally
		{
			stand.DetachRule = null;
			host.Host = stand.Next;
			game.Supported = supported;
			rig.Dispose();
		}
	}
}
