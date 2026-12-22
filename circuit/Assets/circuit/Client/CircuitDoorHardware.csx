/// <summary>Local fittings and press targets retire together without replication or dupe data.</summary>
public sealed class CircuitDoorHardware
{
	static readonly List<CircuitDoorHardware> visible = new();
	const int Limit = 24;
	Component owner;
	string kind;
	int finish;
	bool reversed;
	GameObject holder;
	GameObject front;
	GameObject back;
	GameObject frontKeys;
	GameObject backKeys;

	public void SyncKeys()
	{
		if ( !frontKeys.IsValid() || !backKeys.IsValid() ) return;
		var detailed = CircuitKeypadFace.IsDetailed( owner );
		var rear = owner is CircuitDoorDevice door && door.BackDetailed;
		var showFront = !detailed || rear;
		var showBack = !detailed || !rear;
		if ( frontKeys.Enabled != showFront ) frontKeys.Enabled = showFront;
		if ( backKeys.Enabled != showBack ) backKeys.Enabled = showBack;
	}

	bool Complete() => owner.IsValid() && holder.IsValid() && front.IsValid() && back.IsValid() &&
		(kind != "keypad" || (frontKeys.IsValid() && backKeys.IsValid()));

	public static void Release( Component device )
	{
		for ( var i = visible.Count - 1; i >= 0; i-- )
		{
			var slot = visible[i];
			if ( slot.owner != device && slot.Complete() ) continue;
			if ( slot.kind == "keypad" ) CircuitKeypadFace.Release( slot.owner );
			if ( slot.holder.IsValid() )
			{
				slot.holder.Enabled = false;
				slot.holder.Destroy();
			}
			visible.RemoveAt( i );
		}
	}

	public static CircuitDoorHardware Update( Component device, string hardware, int district = 0 )
	{
		var camera = Game.ActiveScene?.Camera;
		if ( !camera.IsValid() || !device.IsValid() || hardware == "bare" )
		{
			if ( visible.Count > 0 ) Release( device );
			return null;
		}
		var pose = CircuitDoorMount.Pose( device.GameObject, hardware );
		var eye = camera.WorldPosition;
		var distance = eye.DistanceSquared( pose.Position );
		if ( pose.Scale.x <= 0 || distance > 640f * 640f )
		{
			Release( device );
			return null;
		}
		var rear = CircuitDoorMount.BackPose( device.GameObject, hardware );
		if ( rear.Scale.x <= 0 )
		{
			Release( device );
			return null;
		}
		var reverse = CircuitDoorMount.Reverse( device.GameObject, pose );
		CircuitDoorHardware replace = null;
		foreach ( var slot in visible )
		{
			if ( !slot.Complete() )
			{
				replace = slot;
				continue;
			}
			if ( slot.owner == device )
			{
				if ( slot.kind != hardware || slot.reversed != reverse || slot.finish != district )
				{
					replace = slot;
					break;
				}
				slot.holder.WorldTransform = pose;
				slot.back.WorldTransform = rear;
				return slot;
			}
			if ( visible.Count < Limit ) continue;
			var other = eye.DistanceSquared( slot.holder.WorldPosition );
			if ( other > distance )
			{
				distance = other;
				replace = slot;
			}
		}
		if ( !CircuitDoorMount.Available( hardware, district ) )
		{
			Release( device );
			return null;
		}
		if ( replace is not null ) Release( replace.owner );
		if ( visible.Count >= Limit ) return null;

		var root = new GameObject( true, "circuit_door_hardware" );
		root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		root.WorldTransform = pose;
		var created = new CircuitDoorHardware { owner = device, holder = root, kind = hardware, finish = district, reversed = reverse };
		// Both sides share the slot and lifetime. Never publish a half-built fitting.
		if ( !created.BuildSide( pose, reverse, false ) || !created.BuildSide( rear, !reverse, true ) )
		{
			root.Enabled = false;
			root.Destroy();
			return null;
		}
		visible.Add( created );
		return created;
	}

	bool BuildSide( Transform pose, bool reverse, bool isBack )
	{
		var count = CircuitDoorMount.Parts( kind );
		if ( count == 0 ) return false;
		var parent = holder;
		for ( var i = 0; i < count; i++ )
		{
			var part = CircuitDoorMount.PartModel( kind, i, finish, reverse );
			var transform = CircuitDoorMount.PartPose( pose, kind, part, i, finish, reverse );
			if ( transform.Scale.x <= 0 ) return false;
			var go = new GameObject( parent, true, "fitting" );
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			go.NetworkMode = NetworkMode.Never;
			go.WorldTransform = transform;
			var renderer = go.AddComponent<ModelRenderer>();
			renderer.Model = part;
			renderer.Tint = Color.White;
			if ( i == 0 )
			{
				if ( isBack ) back = go;
				else front = go;
				CircuitDoorDevice.AddPressTarget( owner, go, part, isBack );
				// Idle keys follow their casting as the leaf moves or changes thickness.
				parent = go;
			}
			else if ( kind == "keypad" && i == 1 )
			{
				if ( isBack ) backKeys = go;
				else frontKeys = go;
			}
		}
		return true;
	}
}
