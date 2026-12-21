//
// Generated from shared/server/BuildGuard.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>Optional extra veto after Blueprint's own rights checks. Check each existing target at commit.</summary>
public sealed class BlueprintBuildGuard
{
	static readonly BlueprintBuildGuard state = new();
	System.Func<Connection, GameObject, bool, bool> check;
	int revision;
	bool checking;

	/// <summary>Current consumer callback, for scoped installation and restoration.</summary>
	public static System.Func<Connection, GameObject, bool, bool> Current() => state.check;

	/// <summary>Pass null to restore standalone behavior.</summary>
	public static void Install( System.Func<Connection, GameObject, bool, bool> check )
	{
		state.revision++;
		state.check = check;
	}

	/// <summary>Duplicate for a copy source, edit for an existing object affected by the operation.</summary>
	public static bool Allows( Connection caller, GameObject target, bool duplicate )
	{
		if ( state.checking )
		{
			state.revision++;
			return false;
		}

		var check = state.check;
		if ( check is null ) return true;
		var before = state.revision;
		state.checking = true;
		try
		{
			return check( caller, target, duplicate ) && state.revision == before;
		}
		catch ( Exception ) { return false; }
		finally { state.checking = false; }
	}
}
