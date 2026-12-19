/// <summary>
/// The policy has permissive defaults (with a server-wide spawn cap and time budgets per tick) and
/// resets every limit.
/// </summary>
public static class StackPolicyTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var policy = new StackPolicy();
		check.Equal( 50, policy.MaxPerStack, "max per stack" );
		check.Equal( 500, policy.MaxTotalProps, "max total" );
		check.Equal( 0, policy.MaxTotalPropsServer, "no server total by default" );
		check.Equal( 30, policy.MaxStacksPerMinute, "rate" );
		check.Equal( 4, policy.SpawnsPerTick, "per tick" );
		check.Equal( 16, policy.SpawnsPerTickTotal, "per tick for the whole server" );
		check.Equal( 0.75, policy.CopyMsPerTick, "copy time per tick" );
		check.Equal( 0.25, policy.RemovalMsPerTick, "removal time per tick" );
		check.Equal( 64, policy.RemoveObjectsPerTick, "objects removed per tick" );
		check.Equal( 8, policy.ImmediateRoots, "copies removed at once" );

		policy.MaxPerStack = 1;
		policy.MaxTotalProps = 2;
		policy.MaxTotalPropsServer = 7;
		policy.MaxStacksPerMinute = 3;
		policy.SpawnsPerTick = 9;
		policy.SpawnsPerTickTotal = 11;
		policy.CopyMsPerTick = 5;
		policy.RemovalMsPerTick = 6;
		policy.RemoveObjectsPerTick = 7;
		policy.ImmediateRoots = 1;
		policy.Reset();
		check.Equal( 50, policy.MaxPerStack, "reset max per stack" );
		check.Equal( 500, policy.MaxTotalProps, "reset max total" );
		check.Equal( 0, policy.MaxTotalPropsServer, "reset server total" );
		check.Equal( 30, policy.MaxStacksPerMinute, "reset rate" );
		check.Equal( 4, policy.SpawnsPerTick, "reset per tick" );
		check.Equal( 16, policy.SpawnsPerTickTotal, "reset per tick for the whole server" );
		check.Equal( 0.75, policy.CopyMsPerTick, "reset copy time" );
		check.Equal( 0.25, policy.RemovalMsPerTick, "reset removal time" );
		check.Equal( 64, policy.RemoveObjectsPerTick, "reset objects removed" );
		check.Equal( 8, policy.ImmediateRoots, "reset copies removed at once" );

		return check.Result();
	}
}
