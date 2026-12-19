/// <summary>
/// The host side of Blueprint is plugged in and refuses or allows the way its tools expect.
/// </summary>
public static class BlueprintHostTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var probe = BlueprintHost.Hooks().Probe;
		check.True( probe is not null, "the host hook is set on the host" );
		if ( probe is null ) return check.Result();

		check.Equal( "blueprint.refuse.unavailable", probe( null, null ), "no caller is refused" );
		check.Equal( "blueprint.refuse.no_target", probe( Connection.Local, null ), "no target is refused" );

		var target = new GameObject( true, "blueprint_test_target" );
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
