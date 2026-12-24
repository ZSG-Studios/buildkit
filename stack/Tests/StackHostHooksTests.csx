/// <summary>
/// The host side of Stack is plugged in: the host object is set and reflects the policy.
/// </summary>
public static class StackHostHooksTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var hooks = StackHost.Hooks();
		check.True( hooks.Host is not null, "host side set on the host" );
		if ( hooks.Host is null ) return check.Result();

		var policy = StackServerHost.Policy();
		try
		{
			check.Equal( 10, hooks.MaxPerStack(), "default tool ceiling" );
			policy.MaxPerStack = 0;
			check.Equal( 10, hooks.MaxPerStack(), "lifting the server quota retains the tool ceiling" );
			policy.MaxPerStack = 7;
			check.Equal( 7, hooks.MaxPerStack(), "limit follows the policy" );
		}
		finally
		{
			policy.Reset();
		}

		return check.Result();
	}
}
