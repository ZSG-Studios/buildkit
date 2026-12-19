/// <summary>
/// The host side of Circuit is plugged in and refuses or allows the way its tools expect.
/// </summary>
public static class CircuitHostTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var probe = CircuitHost.Hooks().Probe;
		check.True( probe is not null, "the host hook is set on the host" );
		if ( probe is null ) return check.Result();

		check.Equal( "circuit.refuse.unavailable", probe( null, null ), "no caller is refused" );
		check.Equal( "circuit.refuse.no_target", probe( Connection.Local, null ), "no target is refused" );

		var target = new GameObject( true, "circuit_test_target" );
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
