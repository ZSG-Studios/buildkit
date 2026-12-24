new CircuitDoorService().Publish();

/// <summary>Circuit's fitted locks and managed map doors as host services, for an addon that may not name
/// Circuit's types. Every call is checked by CircuitDoorExtension and the game's door hooks as before.</summary>
public sealed class CircuitDoorService
{
	const string Prefix = "buildkit.circuit.v1.door.";

	public void Publish()
	{
		System.Func<GameObject, Component> resolve = hit => CircuitDoorExtension.Resolve( hit );
		System.Func<GameObject, bool, bool> locked = ( root, electronic ) => CircuitDoorExtension.Locked( root, electronic );
		System.Func<GameObject, GameObject, bool, bool> allowed = ( root, actor, electronic ) => CircuitDoorExtension.Allowed( root, actor, electronic );
		System.Func<GameObject, GameObject, bool, bool> unlock = ( root, actor, electronic ) => CircuitDoorExtension.Unlock( root, actor, electronic );
		System.Func<GameObject, string> stamp = root => CircuitDoorExtension.Stamp( root );
		System.Func<GameObject, bool> claimed = root => CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;
		System.Func<GameObject, Connection, string, bool> permits = ( root, caller, action ) => Claim( root, caller, action, false );
		System.Func<GameObject, Connection, string, bool> act = ( root, caller, action ) => Claim( root, caller, action, true );
		var services = Game.Scripting.Globals;
		services.Set( Prefix + "resolve", resolve );
		services.Set( Prefix + "locked", locked );
		services.Set( Prefix + "allowed", allowed );
		services.Set( Prefix + "unlock", unlock );
		services.Set( Prefix + "stamp", stamp );
		services.Set( Prefix + "claimed", claimed );
		services.Set( Prefix + "permits", permits );
		services.Set( Prefix + "act", act );
	}

	// The same as Play's helper: a claimed door needs the game's permission and its action, for locking only.
	static bool Claim( GameObject root, Connection caller, string action, bool perform )
	{
		var game = CircuitDoorApi.Hooks();
		if ( (action != "lock" && action != "unlock") || game.Supported?.Invoke( root ) != true ) return false;
		if ( perform ) return game.Allowed is not null && game.Act?.Invoke( root, caller, action ) == true;
		return game.Act is not null && game.Allowed?.Invoke( root, caller, action ) == true;
	}
}
