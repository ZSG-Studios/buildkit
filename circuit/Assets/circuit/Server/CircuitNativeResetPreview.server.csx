/// <summary>One short-lived host preview per caller. No scene, device, wire or callback
/// references survive here. A confirmation consumes its preview, even on rejection.</summary>
public sealed class CircuitNativeResetPreview
{
	static readonly Dictionary<Guid, CircuitNativeResetPreview> pending = new();
	string entry;
	string settings;
	float scale;
	double created;
	Transform pose;
	string signature;
	string pair;

	public static void Cancel( Connection caller )
	{
		if ( caller is not null ) pending.Remove( caller.Id );
	}

	// Host-only identity, separate from wire rows. Empty means unpaired, null means inconsistent.
	public static string Pair( CircuitComponent part, out int kind )
	{
		kind = 0;
		if ( !part.IsValid() || part.GameObject.IsDestroyed ) return null;
		var plug = part as CircuitDataPlug;
		var socket = part as CircuitDataSocket;
		if ( plug is null && socket is null ) return "";
		if ( plug is not null )
		{
			socket = plug.Socket as CircuitDataSocket;
			if ( socket is null && plug.Socket is not null ) return null;
		}
		else plug = socket.Plug;
		if ( (socket is not null && !socket.IsValid()) || (plug is not null && !plug.IsValid()) ) return null;

		// A dangling reverse reference must not be mistaken for an unpaired device.
		// Only on connector changes, using the host's active registry, never the scene.
		var live = CircuitSystem.State().Live;
		var hold = socket?.Hold;
		foreach ( var other in live )
		{
			if ( !other.IsValid() ) continue;
			if ( other is CircuitDataSocket s && s != socket &&
				((plug is not null && s.Plug == plug) || (hold is not null && s.Hold == hold)) ) return null;
			if ( socket is not null && other is CircuitDataPlug p && p != plug && p.Socket == socket ) return null;
		}
		if ( socket is null ) return "";
		if ( plug is null ) return socket.Hold is null ? "" : null;
		if ( !plug.Active || !socket.Active ||
			plug.GameObject.IsDestroyed || socket.GameObject.IsDestroyed || !live.Contains( plug ) || !live.Contains( socket ) ||
			plug.Socket != socket || socket.Plug != plug || plug.Scene != socket.Scene || plug.GameObject.Root == socket.GameObject.Root ||
			CircuitLimits.IsPendingTarget( plug ) || CircuitLimits.IsPendingTarget( socket ) ||
			!CircuitPhysics.MayTouch( socket, plug.GameObject ) ) return null;

		var identity = $"{plug.GameObject.Id:N}/{plug.Id:N}/{plug.Owner?.Id}/{socket.GameObject.Id:N}/{socket.Id:N}/{socket.Owner?.Id}";
		if ( hold is null )
		{
			kind = 1;
			return identity;
		}

		// Match the actual transient child created by Connect, never a mount on either root.
		var anchor = CircuitPhysics.Body( socket )?.GameObject ?? socket.GameObject;
		var body = CircuitPhysics.Body( plug );
		if ( !hold.IsValid() || hold.IsDestroyed || hold.Parent != anchor || !body.IsValid() ||
			anchor.IsDestroyed || body.GameObject.IsDestroyed || hold.Name != "circuit_weld" ||
			!hold.Tags.Has( "constraint" ) || !hold.Flags.HasFlag( GameObjectFlags.NotSaved ) ||
			!hold.Flags.HasFlag( GameObjectFlags.NotNetworked ) || hold.Children.Any() ||
			!CircuitPhysics.MayJoin( socket, body.GameObject ) ) return null;
		var joint = hold.GetComponent<FixedJoint>( true );
		if ( !joint.IsValid() || !joint.Active || joint.Body != body.GameObject ) return null;
		kind = 2;
		var anchorOwner = anchor.GetComponentInParent<Ownable>( true )?.Owner;
		var bodyOwner = body.GetComponentInParent<Ownable>( true )?.Owner;
		return $"{identity}/{anchor.Id:N}/{anchorOwner?.Id}/{hold.Id:N}/{joint.Id:N}/{body.GameObject.Id:N}/{bodyOwner?.Id}";
	}

	public static bool Match( CircuitEditRequest request, string current, string relationship )
	{
		var id = request.Caller.Id;
		var now = Time.NowDouble;
		var world = request.Target.WorldTransform;
		pending.TryGetValue( id, out var old );
		pending.Remove( id );
		if ( string.IsNullOrEmpty( current ) || relationship is null ) return false;
		if ( request.Confirmed && old is not null && now >= old.created && now - old.created < 6 &&
			old.entry == request.Entry && old.settings == request.Settings && old.scale == request.Scale &&
			old.pose.Position == world.Position && old.pose.Rotation == world.Rotation && old.pose.Scale == world.Scale &&
			old.signature == current && old.pair == relationship ) return true;

		if ( pending.Count >= 128 )
			foreach ( var key in pending.Keys.ToList() )
				if ( now < pending[key].created || now - pending[key].created >= 6 ) pending.Remove( key );
		if ( pending.Count < 128 )
			pending[id] = new CircuitNativeResetPreview { entry = request.Entry, settings = request.Settings,
				scale = request.Scale, created = now, pose = world, signature = current, pair = relationship };
		return false;
	}
}
