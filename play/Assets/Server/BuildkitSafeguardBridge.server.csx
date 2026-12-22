BuildkitSafeguardBridge.Install();

/// <summary>Play-only veto after stock rights. Bind once and resolve the target's active scene at use time.</summary>
public static class BuildkitSafeguardBridge
{
	public static void Install()
	{
		System.Func<Connection, GameObject, bool, bool> check = ( caller, target, duplicate ) =>
			Allows( caller, target, duplicate );
		CircuitServerAdapter.InstallPassive( item => item is SafeguardPropSafety && item.IsValid() &&
			Host( item.GameObject ).IsValid() );
		CircuitBuildGuard.Install( check );
		BlueprintBuildGuard.Install( check );
		StackBuildGuard.Install( check );
		AlignBuildGuard.Install( check );
	}

	static SafeguardHost Host( GameObject target )
	{
		if ( !Networking.IsHost || !target.IsValid() || target.IsDestroyed ) return null;
		var scene = target.Scene;
		if ( !scene.IsValid() || scene.IsDestroyed || scene.IsEditor || scene != Game.ActiveScene ) return null;
		return scene.GetSystem<BuildkitSafeguardStartup>()?.Current();
	}

	static bool Allows( Connection caller, GameObject target, bool duplicate )
	{
		var host = Host( target );
		return host.IsValid() &&
			host.AllowsExisting( caller, target, duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit ) &&
			Host( target ) == host;
	}
}
