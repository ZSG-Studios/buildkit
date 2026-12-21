public static class CircuitDoorApi
{
	static readonly CircuitDoorAdapter game = new();
	static readonly CircuitDoorAdapter host = new();

	// External games register these hooks on the host. Clients may supply a
	// separate Supported preview but never authorize or dispatch an action.
	public static CircuitDoorAdapter Hooks() => game;
	public static CircuitDoorAdapter Host() => host;

	public static bool ValidRoot( GameObject root )
		=> root.IsValid() && !root.IsDestroyed && root == root.Root && !root.Tags.Has( "player" );

	public static Model Body( GameObject root )
	{
		if ( !ValidRoot( root ) || ToolMode.IsWorldObject( root ) ) return null;
		var prop = root.GetComponent<Prop>( true );
		var block = root.GetComponent<BuilderProp>( true );
		var body = root.GetComponent<Rigidbody>( true );
		if ( body.IsValid() && (!body.Active || body.MotionEnabled) ) return null;
		if ( block.IsValid() )
			return !prop.IsValid() && CircuitDoorTarget.ReadyBlock( block, root ) ? block.Renderer.Model : null;
		if ( !prop.IsValid() || !prop.Active || (!prop.IsStatic && !body.IsValid()) ||
			prop.Model is null || prop.Model.IsError ) return null;
		return prop.Model;
	}

	public static bool Supported( GameObject root )
	{
		if ( !ValidRoot( root ) ) return false;
		if ( Networking.IsHost ) return host.Supported?.Invoke( root ) ?? false;
		return (game.Supported?.Invoke( root ) ?? false) || Body( root ) is not null;
	}

	public static bool Allowed( GameObject root, Connection caller, string action )
		=> Networking.IsHost && (host.Allowed?.Invoke( root, caller, action ) ?? false);

	public static bool Open( GameObject root )
	{
		if ( !ValidRoot( root ) ) return false;
		if ( Networking.IsHost ) return host.Open?.Invoke( root ) ?? false;
		return (root.GetComponent<CircuitDoorMotion>( true )?.Turn ?? 0) != 0;
	}

	public static bool Locked( GameObject root )
	{
		if ( !ValidRoot( root ) ) return true;
		if ( Networking.IsHost ) return host.Locked?.Invoke( root ) ?? true;
		return Body( root ) is null || (root.GetComponent<CircuitDoorMotion>( true )?.Secured ?? false);
	}

	public static bool Act( GameObject root, Connection caller, string action )
		=> Networking.IsHost && (host.Act?.Invoke( root, caller, action ) ?? false);

	public static bool Detach( GameObject root )
		=> Networking.IsHost && (host.Detach?.Invoke( root ) ?? false);
}
