/// <summary>Client-only fittings. No collider, parenting to the door, replication or dupe data.</summary>
public sealed class CircuitDoorHardware
{
	static readonly List<CircuitDoorHardware> visible = new();
	const int Limit = 24;
	Component owner;
	string kind;
	int finish;
	GameObject holder;
	GameObject idle;

	public void SyncKeys()
	{
		if ( !idle.IsValid() ) return;
		var show = !CircuitKeypadFace.IsDetailed( owner );
		if ( idle.Enabled != show ) idle.Enabled = show;
	}

	public static void Release( Component device )
	{
		for ( var i = visible.Count - 1; i >= 0; i-- )
		{
			var slot = visible[i];
			if ( slot.owner != device && slot.owner.IsValid() && slot.holder.IsValid() ) continue;
			if ( slot.kind == "keypad" ) CircuitKeypadFace.Release( slot.owner );
			if ( slot.holder.IsValid() ) slot.holder.Destroy();
			visible.RemoveAt( i );
		}
	}

	public static CircuitDoorHardware Update( Component device, string hardware, float height, float offset, int side, int district = 0 )
	{
		var camera = Game.ActiveScene?.Camera;
		if ( !camera.IsValid() || !device.IsValid() || hardware == "bare" )
		{
			if ( visible.Count > 0 ) Release( device );
			return null;
		}
		var pose = CircuitDoorMount.Pose( device.GameObject, height, offset, side, hardware );
		var eye = camera.WorldPosition;
		var distance = eye.DistanceSquared( pose.Position );
		if ( pose.Scale.x <= 0 || distance > 640f * 640f )
		{
			Release( device );
			return null;
		}
		CircuitDoorHardware replace = null;
		foreach ( var slot in visible )
		{
			if ( !slot.owner.IsValid() || !slot.holder.IsValid() )
			{
				replace = slot;
				continue;
			}
			if ( slot.owner == device )
			{
				if ( slot.kind != hardware || slot.finish != district || (hardware == "keypad" && !slot.idle.IsValid()) )
				{
					replace = slot;
					break;
				}
				slot.holder.WorldTransform = pose;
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
		var created = new CircuitDoorHardware { owner = device, holder = root, kind = hardware, finish = district };
		for ( var i = 0; i < CircuitDoorMount.Parts( hardware ); i++ )
		{
			var part = CircuitDoorMount.PartModel( hardware, i, district );
			var transform = CircuitDoorMount.PartPose( pose, hardware, part, i, district );
			if ( transform.Scale.x <= 0 )
			{
				root.Destroy();
				return null;
			}
			var go = new GameObject( root, true, "fitting" );
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			go.NetworkMode = NetworkMode.Never;
			go.WorldTransform = transform;
			var renderer = go.AddComponent<ModelRenderer>();
			renderer.Model = part;
			renderer.Tint = Color.White;
			if ( hardware == "keypad" && i == 1 ) created.idle = go;
		}
		visible.Add( created );
		return created;
	}
}
