public class CircuitDoorHostApi
{
	/// <summary>Whatever a stand-in does not override goes here; tests put the real host in.</summary>
	public CircuitDoorHostApi Next { get; set; }

	public virtual bool Supported( GameObject root ) => Next is null ? false : Next.Supported( root );
	public virtual bool Allowed( GameObject root, Connection caller, string action ) => Next is null ? false : Next.Allowed( root, caller, action );
	public virtual bool Open( GameObject root ) => Next is null ? false : Next.Open( root );
	public virtual bool Locked( GameObject root ) => Next is null ? true : Next.Locked( root );
	public virtual bool Act( GameObject root, Connection caller, string action ) => Next is null ? false : Next.Act( root, caller, action );
	/// <summary>Another player's lock, picked or hacked. Not an action name, so no wire or remote request reaches it.
	/// Never passed to Next: a wrapper that predates this vetoes through Allowed and must not be gone round.</summary>
	public virtual bool Pick( GameObject root, Connection caller, bool commit ) => false;
	public virtual bool Detach( GameObject root ) => Next is null ? false : Next.Detach( root );
}

public sealed class CircuitDoorHostHooks
{
	public CircuitDoorHostApi Host { get; set; }
	public bool Supported( GameObject root ) => Host is null ? false : Host.Supported( root );
	public bool Allowed( GameObject root, Connection caller, string action ) => Host is null ? false : Host.Allowed( root, caller, action );
	public bool Open( GameObject root ) => Host is null ? false : Host.Open( root );
	public bool Locked( GameObject root ) => Host is null ? true : Host.Locked( root );
	public bool Act( GameObject root, Connection caller, string action ) => Host is null ? false : Host.Act( root, caller, action );
	public bool Detach( GameObject root ) => Host is null ? false : Host.Detach( root );
	public bool Pick( GameObject root, Connection caller, bool commit ) => Host is null ? false : Host.Pick( root, caller, commit );
}

public static class CircuitDoorApi
{
	static readonly CircuitDoorAdapter game = new();
	static readonly CircuitDoorHostHooks host = new();

	// External games register these hooks on the host. Clients may supply a
	// separate Supported preview but never authorize or dispatch an action.
	public static CircuitDoorAdapter Hooks() => game;
	public static CircuitDoorHostHooks Host() => host;

	// A map can have many leaves below the same root. Never promote a hit on
	// a native door to the map or to another leaf sharing that hierarchy.
	public static GameObject Resolve( GameObject hit )
	{
		if ( !hit.IsValid() || hit.IsDestroyed ) return null;
		for ( var leaf = hit; leaf.IsValid() && leaf != hit.Scene; leaf = leaf.Parent )
		{
			if ( leaf.IsDestroyed || leaf.Tags.Has( "player" ) || leaf.GetComponent<MapInstance>( true ).IsValid() ) return null;
			// A game may claim a non-native leaf, with the collider below it.
			// Never cross an existing fitting or a disabled native door.
			if ( leaf.GetComponent<CircuitDoorDevice>( true ).IsValid() || CircuitNativeDoor.Has( leaf ) ||
				game.Supported?.Invoke( leaf ) == true || leaf == hit.Root ) return leaf;
		}
		return null;
	}

	public static bool ValidRoot( GameObject root )
		=> root.IsValid() && !root.IsDestroyed && root.Root.IsValid() && !root.Root.IsDestroyed &&
			!root.Tags.Has( "player" ) && !root.Root.Tags.Has( "player" ) &&
			!root.GetComponent<MapInstance>( true ).IsValid() &&
			(root == root.Root || CircuitNativeDoor.Has( root ) || root.GetComponent<CircuitDoorDevice>( true ).IsValid() ||
				game.Supported?.Invoke( root ) == true);

	public static Model Body( GameObject root )
	{
		if ( !ValidRoot( root ) ) return null;
		if ( CircuitNativeDoor.Has( root ) ) return CircuitNativeDoor.Body( root );
		if ( ToolMode.IsWorldObject( root ) ) return null;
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

	// Only the five shipped leaves qualify for a new local hinge. A frame,
	// loose handle, generic slab or similarly named workshop asset does not.
	public static bool SandboxPanel( GameObject root )
	{
		if ( !ValidRoot( root ) || root != root.Root || !root.GetComponent<Prop>( true ).IsValid() ) return false;
		var path = Body( root )?.Name;
		return path == "models/sbox/doors/door_a/door_a.vmdl" ||
			path == "models/sbox/doors/door_b/door_b.vmdl" ||
			path == "models/sbox/doors/door_b/door_b2.vmdl" ||
			path == "models/sbox/doors/door_metal_a/door_metal_a.vmdl" ||
			path == "models/sbox/doors/door_metal_b/door_metal_b.vmdl";
	}

	// Supported includes previously fitted saves. Installation always requires
	// a bare root. For game doors the adapter must also authorize "install".
	public static bool CanInstall( GameObject root )
	{
		if ( !ValidRoot( root ) || !root.Active || !Supported( root ) ) return false;
		var peer = CircuitNativeDoor.Partner( root );
		if ( peer is not null && (!ValidRoot( peer ) || peer.GetComponent<CircuitComponent>( true ).IsValid() ||
			peer.GetComponent<CircuitDoorMotion>( true ).IsValid()) ) return false;
		return !root.GetComponent<CircuitComponent>( true ).IsValid() &&
			!root.GetComponent<CircuitDoorMotion>( true ).IsValid();
	}

	public static bool Supported( GameObject root )
	{
		if ( !ValidRoot( root ) ) return false;
		if ( Networking.IsHost ) return host.Supported( root );
		if ( CircuitNativeDoor.Has( root ) )
			return game.Supported?.Invoke( root ) == true ? CircuitNativeDoor.Supported( root ) :
				CircuitNativeDoor.Adapter().Supported?.Invoke( root ) == true;
		return (game.Supported?.Invoke( root ) ?? false) ||
			(root.GetComponent<CircuitDoorDevice>( true ).IsValid() ? Body( root ) is not null : SandboxPanel( root ));
	}

	public static bool Allowed( GameObject root, Connection caller, string action )
		=> Networking.IsHost && (host.Allowed( root, caller, action ));

	public static bool Open( GameObject root )
	{
		if ( !ValidRoot( root ) ) return false;
		if ( Networking.IsHost ) return host.Open( root );
		if ( CircuitNativeDoor.Has( root ) ) return CircuitNativeDoor.Open( root );
		return (root.GetComponent<CircuitDoorMotion>( true )?.Turn ?? 0) != 0;
	}

	public static bool Locked( GameObject root )
	{
		if ( !ValidRoot( root ) ) return true;
		if ( Networking.IsHost ) return host.Locked( root );
		if ( CircuitNativeDoor.Has( root ) ) return CircuitNativeDoor.Locked( root );
		return Body( root ) is null || (root.GetComponent<CircuitDoorMotion>( true )?.Secured ?? false);
	}

	public static bool Act( GameObject root, Connection caller, string action )
		=> Networking.IsHost && (host.Act( root, caller, action ));

	/// <summary>For the timed Lockpick and Hackpad only: the caller checks the item, aim, reach and hold.</summary>
	public static bool Pick( GameObject root, Connection caller, bool commit )
		=> Networking.IsHost && (host.Pick( root, caller, commit ));

	public static bool Detach( GameObject root )
		=> Networking.IsHost && (host.Detach( root ));
}
