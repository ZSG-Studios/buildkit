// Optional consumer. Install this server script only in a game mounting both addons.
AccessDoorBridge.Install( ( root ) => CircuitDoorExtension.Resolve( root ), ( root, electronic ) => CircuitDoorExtension.Locked( root, electronic ),
	( root, actor, electronic ) => CircuitDoorExtension.Allowed( root, actor, electronic ), ( root, actor, electronic ) => CircuitDoorExtension.Unlock( root, actor, electronic ), ( root ) => CircuitDoorExtension.Stamp( root ) );

// Consult the current game hooks on every call, including changes after startup.
var policy = AccessMapPolicy.State();
policy.Supported = ( GameObject root ) => CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true;
policy.Allowed = ( GameObject root, Connection caller, string action ) =>
{
	var game = CircuitDoorApi.Hooks();
	return (action == "lock" || action == "unlock") && game.Supported?.Invoke( root ) == true && game.Act is not null &&
		game.Allowed?.Invoke( root, caller, action ) == true;
};
policy.Act = ( GameObject root, Connection caller, string action ) =>
{
	var game = CircuitDoorApi.Hooks();
	return (action == "lock" || action == "unlock") && game.Supported?.Invoke( root ) == true && game.Allowed is not null &&
		game.Act?.Invoke( root, caller, action ) == true;
};
