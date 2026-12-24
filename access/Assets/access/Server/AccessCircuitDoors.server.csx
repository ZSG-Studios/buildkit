// The Lockpick and Hackpad work Circuit's fitted locks. Circuit is reached through the services it publishes,
// so nothing here needs it: without Circuit every answer is "no lock".
AccessCircuitDoors.Connect();

/// <summary>Circuit's fitted locks as Access's door provider. A game that installed its own keeps it.</summary>
public sealed class AccessCircuitDoors : AccessDoorApi
{
	public const string Prefix = "buildkit.circuit.v1.door.";

	public static void Connect()
	{
		if ( AccessDoorBridge.State().Host is null ) AccessDoorBridge.Install( new AccessCircuitDoors() );
		var policy = AccessMapPolicy.State();
		if ( policy.Host is null && policy.Supported is null && policy.Allowed is null && policy.Act is null )
			policy.Host = new AccessCircuitMapDoors();
	}

	public override Component Resolve( GameObject hit ) => Game.Scripting.Globals.Get<System.Func<GameObject, Component>>( Prefix + "resolve", null )?.Invoke( hit );
	public override bool Locked( GameObject root, bool electronic ) =>
		Game.Scripting.Globals.Get<System.Func<GameObject, bool, bool>>( Prefix + "locked", null )?.Invoke( root, electronic ) == true;
	public override bool Allowed( GameObject root, GameObject actor, bool electronic ) =>
		Game.Scripting.Globals.Get<System.Func<GameObject, GameObject, bool, bool>>( Prefix + "allowed", null )?.Invoke( root, actor, electronic ) == true;
	public override bool Unlock( GameObject root, GameObject actor, bool electronic ) =>
		Game.Scripting.Globals.Get<System.Func<GameObject, GameObject, bool, bool>>( Prefix + "unlock", null )?.Invoke( root, actor, electronic ) == true;
	public override string Stamp( GameObject root ) => Game.Scripting.Globals.Get<System.Func<GameObject, string>>( Prefix + "stamp", null )?.Invoke( root );
	// Circuit refuses or opens another player's lock itself.
	public override bool AllowsOthers( GameObject root ) => true;
}

/// <summary>Map doors a game manages through Circuit's door hooks.</summary>
public sealed class AccessCircuitMapDoors : AccessMapApi
{
	public override bool Supported( GameObject root ) =>
		Game.Scripting.Globals.Get<System.Func<GameObject, bool>>( AccessCircuitDoors.Prefix + "claimed", null )?.Invoke( root ) == true;
	public override bool Allowed( GameObject root, Connection caller, string action ) =>
		Game.Scripting.Globals.Get<System.Func<GameObject, Connection, string, bool>>( AccessCircuitDoors.Prefix + "permits", null )?.Invoke( root, caller, action ) == true;
	public override bool Act( GameObject root, Connection caller, string action ) =>
		Game.Scripting.Globals.Get<System.Func<GameObject, Connection, string, bool>>( AccessCircuitDoors.Prefix + "act", null )?.Invoke( root, caller, action ) == true;
}
