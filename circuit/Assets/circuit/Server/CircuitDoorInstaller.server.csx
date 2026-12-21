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
		var root = request.Target;
		if ( !root.IsValid() || root.IsDestroyed || root.Root != root || root.Tags.Has( "player" ) ||
			!CircuitDoorInstall.Valid( request.Hardware, request.Height, request.Offset, request.Side ) ||
			!CircuitDistrict.Valid( request.District ) || !CircuitDoorMount.Available( request.Hardware, request.District ) ||
			CircuitLimits.IsPendingRoot( root ) || !CircuitDoorApi.Supported( root ) || !InReach( root, caller ) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_target" );
		if ( !CircuitDoorApi.Allowed( root, caller, "install" ) || !CircuitBuildGuard.Allows( caller, root, false ) )
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );
		if ( CircuitDoorApi.Open( root ) || CircuitDoorApi.Locked( root ) )
			return CircuitHostResult.Refuse( "circuit.refuse.door_busy" );
		var attached = root.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		var device = attached as CircuitDoorDevice;
		var fresh = !attached.IsValid();
		if ( !fresh && (!device.IsValid() || !device.Active) ) return CircuitHostResult.Refuse( "circuit.refuse.no_target" );
		if ( fresh )
		{
			var refusal = CircuitLimits.CheckSpawn( caller );
			if ( refusal is not null ) return CircuitHostResult.Refuse( refusal );
		}
		else
		{
			if ( !CircuitLimits.Spawns().TryUse( caller.Id, Time.NowDouble, CircuitPolicy.Current().SpawnsPerSecond ) )
				return CircuitHostResult.Refuse( "circuit.refuse.too_fast" );
			if ( device.Hardware == request.Hardware && device.District == request.District && device.Height == request.Height &&
				device.Offset == request.Offset && device.Side == request.Side ) return CircuitHostResult.Refuse( "circuit.refuse.door_same" );
		}

		var parent = CircuitSystem.State().UndoTokens.Root( root.Scene );
		var marker = new GameObject( parent, false, "circuit_hardware_undo" );
		marker.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		marker.NetworkMode = NetworkMode.Never;
		var undo = marker.AddComponent<CircuitHardwareUndo>();
		try
		{
			if ( fresh ) device = root.AddComponent<CircuitDoorDevice>( false );
			undo.Remember( device, caller.Id, fresh );
			device.Configure( request.Hardware, request.Height, request.Offset, request.Side, request.District );
			if ( fresh ) device.Enabled = true;
			if ( !CircuitSystem.State().Live.Contains( device ) )
			{
				undo.Restore();
				marker.Destroy();
				return CircuitHostResult.Refuse( "circuit.refuse.component_limit" );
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
	static readonly Dictionary<CircuitDoorDevice, CircuitHardwareUndo> latest = new();
	CircuitDoorDevice device;
	CircuitHardwareUndo previous;
	Guid installer;
	string hardware;
	int district;
	float height;
	float offset;
	int side;
	bool created;

	public void Remember( CircuitDoorDevice target, Guid caller, bool fresh )
	{
		device = target;
		installer = caller;
		created = fresh;
		if ( fresh ) return;
		hardware = target.Hardware;
		district = target.District;
		height = target.Height;
		offset = target.Offset;
		side = target.Side;
		latest.TryGetValue( target, out previous );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		markers[GameObject] = this;
		latest[device] = this;
	}

	protected override void OnDestroy()
	{
		markers.Remove( GameObject );
		if ( device is not null && latest.TryGetValue( device, out var top ) && top == this ) latest.Remove( device );
		base.OnDestroy();
	}

	public static void Undone( UndoEvent e )
	{
		if ( e?.Objects is null || markers.Count == 0 ) return;
		foreach ( var marker in e.Objects )
		{
			if ( marker is null || !markers.TryGetValue( marker, out var token ) ) continue;
			markers.Remove( marker );
			if ( token.IsValid() ) token.TryUndo();
		}
	}

	void TryUndo()
	{
		if ( !device.IsValid() || !latest.TryGetValue( device, out var top ) || top != this ) return;
		var root = device.GameObject;
		var caller = Connection.Find( installer );
		if ( caller is null || !root.IsValid() || root.IsDestroyed || root.GetComponent<CircuitDoorDevice>( true ) != device ||
			!CircuitDoorApi.Allowed( root, caller, "install" ) || CircuitDoorApi.Open( root ) || CircuitDoorApi.Locked( root ) ) return;
		if ( !CircuitBuildGuard.Allows( caller, root, false ) || (created && !CircuitDoorApi.Detach( root )) ) return;
		latest.Remove( device );
		if ( previous.IsValid() ) latest[device] = previous;
		Restore();
	}

	public void Restore()
	{
		if ( !device.IsValid() ) return;
		var root = device.GameObject;
		if ( created )
		{
			device.Enabled = false;
			device.Destroy();
		}
		else device.Configure( hardware, height, offset, side, district );
		if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
	}
}
