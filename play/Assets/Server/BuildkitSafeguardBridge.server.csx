BuildkitSafeguardBridge.Install();

/// <summary>Play-only veto after stock rights. Bind once and resolve the target's active scene at use time.</summary>
public static class BuildkitSafeguardBridge
{
	public static void Install()
	{
		CircuitServerAdapter.UsePassive( new BuildkitPassiveRule() );
		CircuitBuildGuard.Use( new BuildkitCircuitRule() );
		BlueprintBuildGuard.Use( new BuildkitBlueprintRule() );
		StackBuildGuard.Use( new BuildkitStackRule() );
		AlignBuildGuard.Use( new BuildkitAlignRule() );
		SignBuildGuard.Use( new BuildkitSignRule() );
		SurfaceBuildGuard.Use( new BuildkitSurfaceRule() );
	}

	static SafeguardHost Host( GameObject target )
	{
		if ( !Networking.IsHost || !target.IsValid() || target.IsDestroyed ) return null;
		var scene = target.Scene;
		if ( !scene.IsValid() || scene.IsDestroyed || scene.IsEditor || scene != Game.ActiveScene ) return null;
		return scene.GetSystem<BuildkitSafeguardStartup>()?.Current();
	}

	public static bool Passive( Component item ) =>
		item is SafeguardPropSafety && item.IsValid() && Host( item.GameObject ).IsValid();

	public static bool Allows( Connection caller, GameObject target, bool duplicate )
	{
		var host = Host( target );
		return host.IsValid() &&
			host.AllowsExisting( caller, target, duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit ) &&
			Host( target ) == host;
	}
}

public sealed class BuildkitCircuitRule : CircuitBuildRule
{
	public override bool Allows( Connection caller, GameObject target, bool duplicate ) =>
		BuildkitSafeguardBridge.Allows( caller, target, duplicate );
}

public sealed class BuildkitBlueprintRule : BlueprintBuildRule
{
	public override bool Allows( Connection caller, GameObject target, bool duplicate ) =>
		BuildkitSafeguardBridge.Allows( caller, target, duplicate );
}

public sealed class BuildkitStackRule : StackBuildRule
{
	public override bool Allows( Connection caller, GameObject target, bool duplicate ) =>
		BuildkitSafeguardBridge.Allows( caller, target, duplicate );
}

public sealed class BuildkitAlignRule : AlignBuildRule
{
	public override bool Allows( Connection caller, GameObject target, bool duplicate ) =>
		BuildkitSafeguardBridge.Allows( caller, target, duplicate );
}

public sealed class BuildkitSignRule : SignBuildRule
{
	public override bool Allows( Connection caller, GameObject target, bool duplicate ) =>
		BuildkitSafeguardBridge.Allows( caller, target, duplicate );
}

public sealed class BuildkitSurfaceRule : SurfaceBuildRule
{
	public override bool Allows( Connection caller, GameObject target, bool duplicate ) =>
		BuildkitSafeguardBridge.Allows( caller, target, duplicate );
}

public sealed class BuildkitPassiveRule : CircuitPassiveRule
{
	public override bool Passive( Component item ) => BuildkitSafeguardBridge.Passive( item );
}
