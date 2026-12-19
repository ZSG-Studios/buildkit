/// <summary>
/// The host side of Stack is plugged in and refuses or allows the way its tools expect.
/// </summary>
public static class StackHostTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var probe = StackHost.Hooks().Probe;
		check.True( probe is not null, "the host hook is set on the host" );
		if ( probe is null ) return check.Result();

		check.Equal( "stack.refuse.unavailable", probe( null, null ), "no caller is refused" );
		check.Equal( "stack.refuse.no_target", probe( Connection.Local, null ), "no target is refused" );

		var target = new GameObject( true, "stack_test_target" );
		try
		{
			check.Equal( null, probe( Connection.Local, target ), "a real object is allowed" );
		}
		finally
		{
			target.Destroy();
		}

		return check.Result();
	}
}
