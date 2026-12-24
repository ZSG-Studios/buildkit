// Optional consumer. Install this server script only in a game mounting both addons.
BuildkitAccessBridge.Install();

public static class BuildkitAccessBridge
{
	public static void Install()
	{
		AccessDoorBridge.Install( new BuildkitDoorAccessApi() );
		AccessMapPolicy.State().Host = new BuildkitMapAccessApi();
	}
}

public sealed class BuildkitDoorAccessApi : AccessDoorApi
{
	public override Component Resolve( GameObject hit ) => CircuitDoorExtension.Resolve( hit );
	public override bool Locked( GameObject root, bool electronic ) => CircuitDoorExtension.Locked( root, electronic );
	public override bool Allowed( GameObject root, GameObject actor, bool electronic ) => CircuitDoorExtension.Allowed( root, actor, electronic );
	public override bool Unlock( GameObject root, GameObject actor, bool electronic ) => CircuitDoorExtension.Unlock( root, actor, electronic );
	public override string Stamp( GameObject root ) => CircuitDoorExtension.Stamp( root );
	// Circuit refuses or opens another player's lock itself.
	public override bool AllowsOthers( GameObject root ) => true;
}

// Consults the current game hooks on every call, including changes after startup.
public sealed class BuildkitMapAccessApi : AccessMapApi
{
	public override bool Supported( GameObject root ) => CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;

	public override bool Allowed( GameObject root, Connection caller, string action )
	{
		var game = CircuitDoorApi.Hooks();
		return (action == "lock" || action == "unlock") && game.Supported?.Invoke( root ) == true && game.Act is not null &&
			game.Allowed?.Invoke( root, caller, action ) == true;
	}

	public override bool Act( GameObject root, Connection caller, string action )
	{
		var game = CircuitDoorApi.Hooks();
		return (action == "lock" || action == "unlock") && game.Supported?.Invoke( root ) == true && game.Allowed is not null &&
			game.Act?.Invoke( root, caller, action ) == true;
	}
}
