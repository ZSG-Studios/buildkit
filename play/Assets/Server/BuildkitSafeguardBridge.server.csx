/// <summary>Optional Play consumer. Stock rights must already have passed for every existing target.</summary>
public sealed class BuildkitSafeguardBridge
{
	SafeguardHost host;

	/// <summary>Return a release action for this installation only. Retired callbacks stay closed.</summary>
	public static System.Action Install()
	{
		var binding = new BuildkitSafeguardBridge { host = SafeguardHost.For( Game.ActiveScene ) };
		System.Func<Connection, GameObject, bool, bool> check = ( caller, target, duplicate ) =>
			binding.Allows( caller, target, duplicate );
		CircuitServerAdapter.InstallPassive( item => item is SafeguardPropSafety && binding.host.IsValid() &&
			binding.host.Active && binding.host.Scene == Game.ActiveScene && item.Scene == binding.host.Scene );
		CircuitBuildGuard.Install( check );
		BlueprintBuildGuard.Install( check );
		StackBuildGuard.Install( check );
		AlignBuildGuard.Install( check );
		return () => { binding.host = null; };
	}

	bool Allows( Connection caller, GameObject target, bool duplicate )
	{
		var current = host;
		return current.IsValid() && current.Active && current.Scene == Game.ActiveScene &&
			current.AllowsExisting( caller, target, duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit ) &&
			host == current && current.IsValid() && current.Active && current.Scene == Game.ActiveScene;
	}
}
