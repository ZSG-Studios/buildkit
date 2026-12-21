/// <summary>Use the real solo session as the recipient of a private grant table.</summary>
public static class SafeguardGrantTests
{
	public static string Run()
	{
		var check = new SafeguardCheck();
		var grants = new SafeguardGrants();
		var actor = Connection.Local;
		const SafeguardAction locks = SafeguardAction.AxisLocks;
		const SafeguardAction collisions = SafeguardAction.Collisions;
		if ( !Networking.IsHost || !SafeguardGrants.Online( actor ) ) return "Solo host required";
		check.True( !grants.Change( null, locks, true, 1, 10, 1 ), "No recipient" );
		check.True( !grants.Change( actor, locks, true, 1, 10, 0 ), "Disabled sharing" );
		check.True( !grants.Change( actor, SafeguardAction.Edit, true, 1, 10, 1 ), "No general edit grant" );
		check.True( grants.Change( actor, locks, true, 1, 10, 1 ), "Grant locks" );
		check.True( grants.Allows( actor, locks, 2, 1 ) && !grants.Allows( actor, collisions, 2, 1 ), "Action scope" );
		check.True( !grants.Allows( actor, locks, 1, 1 ) && !grants.Allows( actor, locks, double.NaN, 1 ), "Bad clock" );
		check.True( grants.Change( actor, collisions, true, 3, 10, 1 ), "Same recipient uses one slot" );
		check.True( grants.Change( actor, locks, false, double.NaN, 0, 0 ), "Revoke when settings unavailable" );
		check.True( !grants.Allows( actor, locks, 4, 1 ) && grants.Allows( actor, collisions, 4, 1 ), "Scoped revoke" );
		check.True( grants.Change( actor, collisions, true, 5, 10, 1 ), "Renew" );
		check.True( grants.Allows( actor, collisions, 14, 1 ) && !grants.Allows( actor, collisions, 15, 1 ), "Renewal replaces deadline" );
		check.True( grants.Change( actor, locks, true, 16, 10, 1 ) && !grants.Allows( actor, locks, 17, 0 )
			&& !grants.Allows( actor, locks, 17, 1 ), "Raising the limit cannot revive a trimmed grant" );
		return check.Result();
	}
}
