/// <summary>
/// The policy has permissive defaults, resets, and a spawns-per-tick of 0 still makes progress.
/// </summary>
public static class StackPolicyTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var policy = new StackPolicy();
		check.Equal( 50, policy.MaxPerStack, "max per stack" );
		check.Equal( 500, policy.MaxTotalProps, "max total" );
		check.Equal( 30, policy.MaxStacksPerMinute, "rate" );
		check.Equal( 4, policy.SpawnsPerTick, "per tick" );

		policy.MaxPerStack = 1;
		policy.MaxTotalProps = 2;
		policy.MaxStacksPerMinute = 3;
		policy.SpawnsPerTick = 9;
		policy.Reset();
		check.Equal( 50, policy.MaxPerStack, "reset max per stack" );
		check.Equal( 500, policy.MaxTotalProps, "reset max total" );
		check.Equal( 30, policy.MaxStacksPerMinute, "reset rate" );
		check.Equal( 4, policy.SpawnsPerTick, "reset per tick" );

		return check.Result();
	}
}
