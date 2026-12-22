var doorInstaller = new CircuitDoorInstaller();
CircuitDoorInstall.Hooks().Apply = doorInstaller.Apply;
CircuitDoorInstall.Hooks().EditFade = doorInstaller.EditFade;

/// <summary>Install on the selected object. Only the separate marker belongs to Sandbox undo.</summary>
public sealed class CircuitDoorInstaller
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

	public string EditFade( CircuitFadeEdit request )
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

	public CircuitHostResult Apply( CircuitDoorRequest request )
	{
		var caller = request?.Caller;
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty )
			return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );
		var seconds = request.UnlockSeconds;
		if ( !CircuitDoorInstall.ValidSeconds( seconds ) ) return CircuitHostResult.Refuse( "circuit.refuse.door_fit" );
		var root = request.Target;
		var peer = CircuitNativeDoor.Partner( root );
		if ( peer is not null && (CircuitLimits.IsPendingRoot( peer ) || !InReach( peer, caller )) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_target" );
		if ( !CircuitDoorApi.ValidRoot( root ) ||
			!CircuitDoorInstall.Valid( request.Hardware ) || !CircuitDistrict.Valid( request.District ) ||
			!CircuitDoorMount.Available( request.Hardware, request.District ) ||
			CircuitLimits.IsPendingRoot( root ) || !CircuitDoorApi.CanInstall( root ) || !InReach( root, caller ) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_target" );
		if ( !CircuitDoorApi.Allowed( root, caller, "install" ) || !CircuitBuildGuard.Allows( caller, root, false ) ||
			(peer is not null && !CircuitBuildGuard.Allows( caller, peer, false )) )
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
public sealed class CircuitDoorReceipt
{
	CircuitDoorDevice device;
	Guid installer;
	GameObject paired;
	Sandbox.Mapping.Door leaf;
	Sandbox.Mapping.Door other;

	public CircuitDoorReceipt( CircuitDoorDevice target, Guid caller )
	{
		device = target;
		if ( target.MapInstaller != Guid.Empty ) target.RemoveFitting = Remove;
		installer = caller;
		paired = target.PairedLeaf;
		var root = target.GameObject;
		leaf = root.GetComponent<Sandbox.Mapping.Door>( true );
		if ( paired.IsValid() ) other = paired.GetComponent<Sandbox.Mapping.Door>( true );
	}

	bool removing;

	bool Aimed( Connection caller, GameObject hit, RemoverTool tool )
	{
		if ( !device.IsValid() || !device.Active || device.MapInstaller != caller.Id || !Same( device.GameObject ) ||
			!hit.IsValid() || (hit != device.GameObject && hit != paired) || !tool.IsValid() || !tool.Active ||
			CircuitDoorDevice.EquippedRemover( Player.FindForConnection( caller ) ) != tool ||
			!CircuitNativeDoor.LocalMap( device.GameObject, caller ) || CircuitLimits.IsPendingRoot( device.GameObject ) ||
			(paired is not null && CircuitLimits.IsPendingRoot( paired )) ) return false;
		var point = tool.TraceSelect();
		return point.IsValid() && !point.IsPlayer && CircuitDoorApi.Resolve( point.GameObject ) == hit &&
			point.GameObject.Network.RootGameObject == hit &&
			!hit.Tags.Has( "removable" ) && !hit.Tags.Has( "debris" ) &&
			point.GameObject.GetBounds().Center.Distance( tool.Player.EyeTransform.Position ) <= 1024f;
	}

	void Remove( Connection caller, GameObject hit )
	{
		if ( removing || !Networking.IsHost || caller is null || caller.Id != installer ||
			!CircuitNativeDoor.LivePlayer( caller ) || CircuitLimits.CheckEdit( caller ) is not null ) return;
		removing = true;
		try
		{
			var tool = CircuitDoorDevice.EquippedRemover( Player.FindForConnection( caller ) );
			if ( !Aimed( caller, hit, tool ) ) return;
			var scene = tool.Scene;
			var action = new IToolActionEvents.ActionData { Tool = tool, Input = ToolInput.Primary, Player = caller };
			scene.RunEvent<IToolActionEvents>( ( IToolActionEvents x ) => x.OnToolAction( action ) );
			if ( action.Cancelled || !Aimed( caller, hit, tool ) ) return;
			TryUndo();
			if ( device.IsValid() && device.Active ) return;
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

	bool ReleaseAutomatic( GameObject root, Connection caller )
	{
		if ( !Same( root ) || !device.AutomaticLock || caller is null ||
			CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true || CircuitDoorApi.Open( root ) ||
			!CircuitDoorApi.Locked( root ) || !CircuitDoorApi.Allowed( root, caller, "unlock" ) ||
			!Same( root ) || !device.AutomaticLock ) return false;
		return CircuitDoorApi.Act( root, caller, "unlock" );
	}

	public void TryUndo()
	{
		if ( !device.IsValid() ) return;
		var root = device.GameObject;
		var caller = Connection.Find( installer );
		if ( caller is null || !Same( root ) ) return;
		var locked = CircuitDoorApi.Locked( root );
		if ( locked && !device.AutomaticLock ) return;
		if ( !CircuitDoorApi.Allowed( root, caller, locked ? "unlock" : "install" ) ||
			!CircuitBuildGuard.Allows( caller, root, false ) || (paired is not null &&
			(!paired.IsValid() || !CircuitBuildGuard.Allows( caller, paired, false ))) || !Same( root ) ) return;
		if ( locked && !ReleaseAutomatic( root, caller ) ) return;
		var detached = false;
		try
		{
			if ( !Same( root ) || !CircuitDoorApi.Allowed( root, caller, "install" ) ||
				CircuitDoorApi.Locked( root ) || (CircuitDoorApi.Open( root ) && (!CircuitNativeDoor.CanFit( root ) ||
				CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true)) || !Same( root ) ||
				!CircuitDoorApi.Detach( root ) ) return;
			detached = true;
			Restore();
		}
		finally
		{
			if ( locked && !detached && Same( root ) ) CircuitDoorAdapterHost.State().Arm( device, caller );
		}
	}

	public void Restore()
	{
		if ( !device.IsValid() ) return;
		var root = device.GameObject;
		// Installation rollback can run after the lock was applied but before network refresh completed.
		if ( device.AutomaticLock && ReleaseAutomatic( root, Connection.Find( installer ) ) && leaf is null )
			CircuitDoorApi.Detach( root );
		device.Enabled = false;
		device.Destroy();
		if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
	}
}
