//
// Generated from shared/server/BuildGuard.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>The consumer's rule. A script reload keeps an object and its methods, and drops a stored delegate.</summary>
public class BlueprintBuildRule
{
	/// <summary>False refuses the action.</summary>
	public virtual bool Allows( Connection caller, GameObject target, bool duplicate ) => true;
}

/// <summary>Optional extra veto after Blueprint's own rights checks. Check each existing target at commit.</summary>
public sealed class BlueprintBuildGuard
{
	static readonly BlueprintBuildGuard state = new();
	BlueprintBuildRule rule;
	System.Func<Connection, GameObject, bool, bool> check;
	int revision;
	// Once something was installed, losing it refuses.
	bool ruleInstalled;
	bool checkInstalled;
	bool checking;
	// The installed check threw, as a delegate does once a reload has replaced the script it came from.
	bool failed;
	double noticed;

	/// <summary>The installed rule, or null.</summary>
	public static BlueprintBuildRule Rule() => state.rule;

	/// <summary>Install the consumer's rule. Pass null to restore standalone behavior.</summary>
	public static void Use( BlueprintBuildRule rule )
	{
		state.revision++;
		state.failed = false;
		state.rule = rule;
		state.ruleInstalled = rule is not null;
	}

	/// <summary>The temporary override, for scoped installation and restoration.</summary>
	public static System.Func<Connection, GameObject, bool, bool> Current() => state.check;

	/// <summary>Replace the rule for a while. Pass null to return to the rule.</summary>
	public static void Install( System.Func<Connection, GameObject, bool, bool> check )
	{
		state.revision++;
		state.failed = false;
		state.check = check;
		state.checkInstalled = check is not null;
	}

	/// <summary>Something that was installed is gone or no longer works, so actions are refused.</summary>
	public static bool Lost() => state.failed || Missing();

	static bool Missing() => (state.ruleInstalled && state.rule is null) || (state.checkInstalled && state.check is null);

	/// <summary>Whether anything beyond the addon's own checks decides.</summary>
	public static bool Active() => state.ruleInstalled || state.checkInstalled;

	/// <summary>Duplicate for a copy source, edit for an existing object affected by the operation.</summary>
	public static bool Allows( Connection caller, GameObject target, bool duplicate )
	{
		if ( state.checking )
		{
			state.revision++;
			return false;
		}

		if ( Missing() )
		{
			Explain( caller );
			return false;
		}

		var check = state.check;
		var rule = state.rule;
		if ( check is null && rule is null ) return true;
		var before = state.revision;
		state.checking = true;
		try
		{
			var allowed = check is not null ? check( caller, target, duplicate ) : rule.Allows( caller, target, duplicate );
			if ( state.revision == before ) state.failed = false;
			return allowed && state.revision == before;
		}
		catch ( Exception )
		{
			if ( state.revision == before )
			{
				state.failed = true;
				Explain( caller );
			}

			return false;
		}
		finally { state.checking = false; }
	}

	// The caller's own refusal reads like a rights problem, so say what really happened.
	static void Explain( Connection caller )
	{
		if ( caller is null || RealTime.Now - state.noticed < 1 ) return;
		state.noticed = RealTime.Now;
		Notices.SendLocalizedNotice( caller, "block", Color.Red, "#blueprint.refuse.guard_lost",
			new Dictionary<string, string>(), 4 );
	}
}
