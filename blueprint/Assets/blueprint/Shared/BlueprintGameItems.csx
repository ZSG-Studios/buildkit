// Generated from shared/GameItems.csx.tmpl by tools/Sync-Shared.ps1.
// Install the same item IDs on the host and clients. These restrictions can only veto actions.
public static class BlueprintGameItems
{
	sealed class BlueprintItemPolicyState
	{
		public readonly HashSet<string> Excluded = new();
		public readonly List<HashSet<string>> Scopes = new();
		public int Revision;
	}

	static readonly BlueprintItemPolicyState policy = new();

	public static int Revision() => policy.Revision;

	public static bool Allows( string id )
	{
		if ( id is null ) return true;
		if ( policy.Excluded.Contains( id ) ) return false;
		foreach ( var scope in policy.Scopes )
			if ( scope.Contains( id ) ) return false;
		return true;
	}

	static bool Valid( string[] ids )
	{
		if ( ids is null ) return false;
		foreach ( var id in ids )
			if ( string.IsNullOrWhiteSpace( id ) || id.Trim() != id ) return false;
		return true;
	}

	/// <summary>Add exclusions for this script lifetime. IDs are exact, including case.</summary>
	public static bool Exclude( string[] ids )
	{
		if ( !Valid( ids ) ) return false;
		var changed = false;
		foreach ( var id in ids ) changed |= policy.Excluded.Add( id );
		if ( changed ) policy.Revision++;
		return true;
	}

	/// <summary>Add a temporary restriction. Invoke the returned action on teardown to release only this scope.</summary>
	public static System.Action Restrict( string[] ids )
	{
		if ( !Valid( ids ) ) return null;
		var scope = new HashSet<string>();
		foreach ( var id in ids ) scope.Add( id );
		policy.Scopes.Add( scope );
		policy.Revision++;
		return () =>
		{
			if ( policy.Scopes.Remove( scope ) ) policy.Revision++;
		};
	}
}
