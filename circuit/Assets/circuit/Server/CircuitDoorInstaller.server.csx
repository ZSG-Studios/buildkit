var doorInstaller = new CircuitDoorInstaller();
CircuitDoorInstall.Hooks().Host = doorInstaller;

/// <summary>Install on the selected object. Only the separate marker belongs to Sandbox undo.</summary>
public sealed class CircuitDoorInstaller : CircuitDoorInstallApi
{
	static bool InReach( GameObject root, Connection caller )
	{
		var pawn = CircuitChipSystem.PlayerObject( caller );
		if ( !pawn.IsValid() || pawn.Scene != root.Scene ) return false;
		var player = pawn.GetComponent<Player>();
		if ( !player.IsValid() ) return false;
		var eye = player.EyeTransform.Position;
		var box = root.GetBounds();
		var lo = box.Mins;
		var hi = box.Maxs;
		if ( !CircuitPlacement.IsFinite( eye ) || !CircuitPlacement.IsFinite( lo ) || !CircuitPlacement.IsFinite( hi ) ||
			lo.x > hi.x || lo.y > hi.y || lo.z > hi.z ) return false;
		var nearest = new Vector3( Math.Clamp( eye.x, lo.x, hi.x ), Math.Clamp( eye.y, lo.y, hi.y ), Math.Clamp( eye.z, lo.z, hi.z ) );
		return eye.Distance( nearest ) <= 1024f;
	}

	public override string EditFade( CircuitFadeEdit request )
	{
		if ( CircuitCatalog.IsExcluded( "control.fading_door" ) ) return "circuit.refuse.unknown_component";
		var caller = request?.Caller;
		var door = request?.Door;
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || !door.IsValid() || !door.Active ||
			door.CatalogId != "control.fading_door" || !CircuitSystem.State().Live.Contains( door ) ||
			CircuitLimits.IsPendingTarget( door ) ) return "circuit.refuse.no_target";
		var root = door.GameObject;
		if ( root.IsDestroyed || root.Root != root || root.GetComponent<CircuitFadingDoor>() != door ||
			!CircuitDoorTarget.OwnedBy( root, caller.Id ) || !CircuitServerAdapter.CanBuild( caller, root ) )
			return "circuit.refuse.not_yours";
		if ( !InReach( root, caller ) ) return "circuit.refuse.no_target";
		if ( door.Activation != request.Previous || door.Seconds != request.PreviousSeconds )
			return "circuit.refuse.stale_preview";
		var refusal = CircuitLimits.CheckEdit( caller );
		if ( refusal is not null ) return refusal;
		if ( request.Settings is null || request.Settings.Length > 512 ) return "circuit.refuse.door_fit";
		var mode = door.Activation;
		var seconds = door.Seconds;
		try
		{
			if ( System.Text.Json.Nodes.JsonNode.Parse( request.Settings ) is not System.Text.Json.Nodes.JsonObject values ||
				(values["Activation"] is null && values["Seconds"] is null) ) return "circuit.refuse.door_fit";
			if ( values["Activation"] is not null ) mode = Json.FromNode<CircuitDoorActivation>( values["Activation"] );
			if ( values["Seconds"] is not null ) seconds = Json.FromNode<float>( values["Seconds"] );
		}
		catch { return "circuit.refuse.door_fit"; }
		if ( (mode != CircuitDoorActivation.Timed && mode != CircuitDoorActivation.Hold && mode != CircuitDoorActivation.Toggle) ||
			!float.IsFinite( seconds ) || seconds < 0.25f || seconds > 30f ) return "circuit.refuse.door_fit";
		door.Seconds = seconds;
		door.Activation = mode;
		if ( root.Network.Active ) root.Network.Refresh( door );
		return null;
	}

	public override CircuitHostResult Apply( CircuitDoorRequest request )
	{
		var caller = request?.Caller;
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty )
			return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );
		var seconds = request.UnlockSeconds;
		if ( !CircuitDoorInstall.ValidSeconds( seconds ) || (request.Label is not null && request.Label.Length > 256) )
			return CircuitHostResult.Refuse( "circuit.refuse.door_fit" );
		var root = request.Target;
		var peer = CircuitNativeDoor.Partner( root );
		if ( peer is not null && (CircuitLimits.IsPendingRoot( peer ) || !InReach( peer, caller )) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_target" );
		if ( !CircuitDoorApi.ValidRoot( root ) ||
			!CircuitDoorInstall.Valid( request.Hardware ) || !CircuitDistrict.Valid( request.District ) ||
			!CircuitDoorMount.Available( request.Hardware, request.District ) ||
			CircuitLimits.IsPendingRoot( root ) || !CircuitDoorApi.CanInstall( root ) || !InReach( root, caller ) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_target" );
		if ( !CircuitDoorApi.Allowed( root, caller, "install" ) || !CircuitToolSelect.Allows( caller, root ) ||
			!CircuitBuildGuard.Allows( caller, root, false ) ||
			(peer is not null && (!CircuitToolSelect.Allows( caller, peer ) || !CircuitBuildGuard.Allows( caller, peer, false ))) )
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );
		var claimed = CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;
		var native = CircuitNativeDoor.Has( root ) && !claimed;
		var map = native && !root.GetComponent<Ownable>( true ).IsValid();
		if ( native ? !CircuitNativeDoor.CanFit( root ) : CircuitDoorApi.Open( root ) || CircuitDoorApi.Locked( root ) )
			return CircuitHostResult.Refuse( "circuit.refuse.door_busy" );
		// Authorization hooks can change the selected root. Never replace an
		// attachment or accept a missing snap surface after those callbacks.
		if ( !CircuitDoorApi.CanInstall( root ) || CircuitLimits.IsPendingRoot( root ) ||
			CircuitDoorMount.Pose( root, request.Hardware ).Scale.x <= 0 )
			return CircuitHostResult.Refuse( "circuit.refuse.door_fit" );
		if ( native && (!CircuitDoorApi.Allowed( root, caller, "install" ) ||
			CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true || map == root.GetComponent<Ownable>( true ).IsValid() ||
			!CircuitDoorApi.CanInstall( root )) )
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );
		if ( CircuitNativeDoor.Partner( root ) != peer || (peer is not null &&
			(!native || CircuitLimits.IsPendingRoot( peer ) || !InReach( peer, caller ) || !InReach( root, caller ))) )
			return CircuitHostResult.Refuse( "circuit.refuse.door_fit" );
		var refusal = CircuitLimits.CheckSpawn( caller );
		if ( refusal is not null ) return CircuitHostResult.Refuse( refusal );

		var parent = CircuitSystem.State().UndoTokens.Root( root.Scene );
		var marker = new GameObject( parent, false, "circuit_hardware_undo" );
		marker.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		marker.NetworkMode = NetworkMode.Never;
		var undo = marker.AddComponent<CircuitHardwareUndo>();
		try
		{
			var device = root.AddComponent<CircuitDoorDevice>( false );
			device.PairedLeaf = peer;
			if ( map ) device.MapInstaller = caller.Id;
			undo.Remember( device, caller.Id );
			device.Configure( request.Hardware, request.District, seconds );
			device.WireLabel = request.Label;
			device.Enabled = true;
			if ( !CircuitSystem.State().Live.Contains( device ) )
			{
				undo.Restore();
				marker.Destroy();
				return CircuitHostResult.Refuse( "circuit.refuse.component_limit" );
			}
			if ( !claimed )
			{
				if ( !CircuitDoorAdapterHost.State().Arm( device, caller ) )
				{
					undo.Restore();
					marker.Destroy();
					return CircuitHostResult.Refuse( "circuit.refuse.door_busy" );
				}
				device.Report( true );
			}
			if ( root.Network.Active ) root.Network.Refresh( device );
			marker.Enabled = true;
			return CircuitHostResult.Done( marker );
		}
		catch
		{
			undo.Restore();
			marker.Destroy();
			throw;
		}
	}
}

public sealed class CircuitHardwareUndo : Component
{
	static readonly Dictionary<GameObject, CircuitHardwareUndo> markers = new();
	CircuitDoorReceipt receipt;
	public void Remember( CircuitDoorDevice target, Guid caller ) => receipt = new CircuitDoorReceipt( target, caller );
	public void Restore() => receipt?.Restore();
	protected override void OnEnabled()
	{
		base.OnEnabled();
		markers[GameObject] = this;
	}

	protected override void OnDestroy()
	{
		markers.Remove( GameObject );
		base.OnDestroy();
	}

	public static void Undone( UndoEvent e )
	{
		if ( e?.Objects is null || markers.Count == 0 ) return;
		foreach ( var marker in e.Objects )
		{
			if ( marker is null || !markers.TryGetValue( marker, out var token ) ) continue;
			markers.Remove( marker );
			if ( token.IsValid() ) token.receipt?.TryUndo();
		}
	}

}

// The installer can remove their map fitting even after the undo history expires.
public sealed class CircuitDoorReceipt : CircuitFittingRemover
{
	CircuitDoorDevice device;
	Guid installer;
	GameObject paired;
	Sandbox.Mapping.Door leaf;
	Sandbox.Mapping.Door other;
	Connection session;
	Ownable owner;
	Ownable peerOwner;
	Guid mapInstaller;

	public CircuitDoorReceipt( CircuitDoorDevice target, Guid caller )
	{
		device = target;
		if ( target.MapInstaller != Guid.Empty ) target.Remover = this;
		installer = caller;
		session = Connection.Find( caller );
		mapInstaller = target.MapInstaller;
		paired = target.PairedLeaf;
		var root = target.GameObject;
		owner = root.GetComponent<Ownable>( true );
		if ( paired.IsValid() ) peerOwner = paired.GetComponent<Ownable>( true );
		leaf = root.GetComponent<Sandbox.Mapping.Door>( true );
		if ( paired.IsValid() ) other = paired.GetComponent<Sandbox.Mapping.Door>( true );
	}

	bool removing;

	ToolMode.SelectionPoint RemovalPoint( Connection caller, GameObject hit, RemoverTool tool )
	{
		if ( !device.IsValid() || !device.Active || device.MapInstaller != caller.Id || !Same( device.GameObject ) ||
			!hit.IsValid() || (hit != device.GameObject && hit != paired) || !tool.IsValid() || !tool.Active ||
			CircuitDoorDevice.EquippedRemover( Player.FindForConnection( caller ) ) != tool ||
			!CircuitNativeDoor.LocalMap( device.GameObject, caller ) || CircuitLimits.IsPendingRoot( device.GameObject ) ||
			(paired is not null && CircuitLimits.IsPendingRoot( paired )) ) return default;
		var point = tool.TraceSelect();
		if ( !point.IsValid() || point.IsPlayer || CircuitDoorApi.Resolve( point.GameObject ) != hit ||
			CircuitNativeDoor.Fitting( hit ) != device ) return default;
		// The collider can be below the leaf. Never let stock Remover also destroy its network root.
		var stock = point.GameObject.Network.RootGameObject;
		return stock.IsValid() && !stock.Tags.Has( "removable" ) && !stock.Tags.Has( "debris" ) &&
			!hit.Tags.Has( "removable" ) && !hit.Tags.Has( "debris" ) &&
			point.WorldPosition().Distance( tool.Player.EyeTransform.Position ) <= 1024f ? point : default;
	}

	public override void Remove( Connection caller, GameObject hit )
	{
		if ( removing || !Networking.IsHost || caller is null || caller.Id != installer ||
			!CircuitNativeDoor.LivePlayer( caller ) || CircuitLimits.CheckEdit( caller ) is not null ) return;
		removing = true;
		try
		{
			var tool = CircuitDoorDevice.EquippedRemover( Player.FindForConnection( caller ) );
			if ( !RemovalPoint( caller, hit, tool ).IsValid() ) return;
			var scene = tool.Scene;
			var action = new IToolActionEvents.ActionData { Tool = tool, Input = ToolInput.Primary, Player = caller };
			scene.RunEvent<IToolActionEvents>( ( IToolActionEvents x ) => x.OnToolAction( action ) );
			if ( action.Cancelled ) return;
			var point = RemovalPoint( caller, hit, tool );
			if ( !point.IsValid() ) return;
			TryUndo();
			if ( device.IsValid() && device.Active ) return;
			// A map leaf never fires the stock Remover shot. Broadcast once at the verified hit.
			if ( tool.IsValid() && point.IsValid() ) tool.ShootEffects( point );
			var post = new IToolActionEvents.PostActionData { Tool = tool, Input = ToolInput.Primary, Player = caller };
			scene.RunEvent<IToolActionEvents>( ( IToolActionEvents x ) => x.OnPostToolAction( post ) );
		}
		finally { removing = false; }
	}

	bool Same( GameObject root )
	{
		return device.IsValid() && root.IsValid() && !root.IsDestroyed && device.GameObject == root &&
			root.GetComponent<CircuitDoorDevice>( true ) == device && device.PairedLeaf == paired &&
			CircuitNativeDoor.Partner( root ) == paired && root.GetComponent<Sandbox.Mapping.Door>( true ) == leaf &&
			(leaf is null || leaf.IsValid()) && (paired is null || (paired.IsValid() && other.IsValid() &&
				paired.GetComponent<Sandbox.Mapping.Door>( true ) == other));
	}

	bool LocalOwner( GameObject root, Connection caller )
	{
		if ( caller is null || caller != session || Connection.Find( installer ) != caller || !Same( root ) ||
			!device.Active || device.MapInstaller != mapInstaller || root.IsProxy ||
			root.GetComponent<Ownable>( true ) != owner || (paired is not null &&
			(paired.IsProxy || paired.GetComponent<Ownable>( true ) != peerOwner)) ) return false;
		if ( mapInstaller != Guid.Empty )
			return mapInstaller == installer && owner is null && peerOwner is null && device.Owner is null &&
				CircuitNativeDoor.LocalMap( root, caller );
		return owner.IsValid() && owner.Active && owner.Owner == caller && device.Owner == caller &&
			(paired is null || (peerOwner.IsValid() && peerOwner.Active && peerOwner.Owner == caller));
	}

	// A hook can replace a hinge or add a second lock without replacing its GameObject.
	bool SameMechanism( GameObject root, CircuitDoorMotion motion )
	{
		if ( !Same( root ) ) return false;
		if ( leaf is null ? !motion.IsValid() : motion is not null ) return false;
		if ( root.GetComponent<CircuitDoorMotion>( true ) != motion ) return false;
		foreach ( var part in root.Components.GetAll<Component>( FindMode.EverythingInSelf ) )
			if ( (part is CircuitDoorMotion && part != motion) || (part is Sandbox.Mapping.Door && part != leaf) ||
				(part is CircuitDoorDevice && part != device) ) return false;
		if ( paired is not null )
			foreach ( var part in paired.Components.GetAll<Component>( FindMode.EverythingInSelf ) )
				if ( part is CircuitDoorMotion || part is CircuitDoorDevice ||
					(part is Sandbox.Mapping.Door && part != other) ) return false;
		return true;
	}

	bool ReleaseLock( GameObject root, Connection caller, bool automatic )
	{
		if ( !LocalOwner( root, caller ) || !device.HoldsLock( caller ) ||
			CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true || CircuitDoorApi.Open( root ) ||
			!CircuitDoorApi.Locked( root ) || !CircuitDoorApi.Allowed( root, caller, "unlock" ) ||
			!LocalOwner( root, caller ) || device.AutomaticLock != automatic || !device.HoldsLock( caller ) ) return false;
		return CircuitDoorAdapterHost.State().SetFittingLock( device, caller, false );
	}

	public void TryUndo()
	{
		if ( !device.IsValid() ) return;
		var root = device.GameObject;
		var caller = Connection.Find( installer );
		if ( caller is null || caller != session || !Same( root ) ) return;
		var locked = CircuitDoorApi.Locked( root );
		var automatic = device.AutomaticLock;
		var motion = root.GetComponent<CircuitDoorMotion>( true );
		if ( locked && !device.HoldsLock( caller ) ) return;
		if ( !CircuitDoorApi.Allowed( root, caller, locked ? "unlock" : "install" ) ||
			!CircuitBuildGuard.Allows( caller, root, false ) || (paired is not null &&
			(!paired.IsValid() || !CircuitBuildGuard.Allows( caller, paired, false ))) || !Same( root ) ) return;
		if ( locked && (!SameMechanism( root, motion ) || !ReleaseLock( root, caller, automatic )) ) return;
		var detached = false;
		try
		{
			if ( !Same( root ) || !CircuitDoorApi.Allowed( root, caller, "install" ) ||
				CircuitDoorApi.Locked( root ) || (CircuitDoorApi.Open( root ) && (!CircuitNativeDoor.CanFit( root ) ||
				CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true)) || !Same( root ) ||
				(locked && (!LocalOwner( root, caller ) || CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true ||
					!SameMechanism( root, motion ))) ||
				!CircuitDoorApi.Detach( root ) ) return;
			detached = true;
			Restore();
		}
		finally
		{
			if ( locked && !detached && LocalOwner( root, caller ) && SameMechanism( root, motion ) &&
				CircuitDoorAdapterHost.State().SetFittingLock( device, caller, true ) )
				device.AutomaticLock = automatic;
		}
	}

	public void Restore()
	{
		if ( !device.IsValid() ) return;
		var root = device.GameObject;
		// Installation rollback can run after the lock was applied but before network refresh completed.
		if ( device.AutomaticLock && ReleaseLock( root, Connection.Find( installer ), true ) && leaf is null )
			CircuitDoorApi.Detach( root );
		device.Enabled = false;
		device.Destroy();
		if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
	}
}
