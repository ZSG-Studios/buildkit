/// <summary>
/// The policy has permissive defaults (with a server-wide spawn budget per tick) and resets every limit.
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
		check.Equal( 32, policy.SpawnsPerTickTotal, "per tick for the whole server" );

		policy.MaxPerStack = 1;
		policy.MaxTotalProps = 2;
		policy.MaxTotalPropsServer = 7;
		policy.MaxStacksPerMinute = 3;
		policy.SpawnsPerTick = 9;
		policy.SpawnsPerTickTotal = 11;
		policy.Reset();
		check.Equal( 50, policy.MaxPerStack, "reset max per stack" );
		check.Equal( 500, policy.MaxTotalProps, "reset max total" );
		check.Equal( 0, policy.MaxTotalPropsServer, "reset server total" );
		check.Equal( 30, policy.MaxStacksPerMinute, "reset rate" );
		check.Equal( 4, policy.SpawnsPerTick, "reset per tick" );
		check.Equal( 32, policy.SpawnsPerTickTotal, "reset per tick for the whole server" );

		return check.Result();
	}
}
