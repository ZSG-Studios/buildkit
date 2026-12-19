/// <summary>
/// The ghost tint is the shared valid/invalid look.
/// </summary>
public static class StackLookTests
{
	public static string Run()
	{
		var check = new StackCheck();
		check.Equal( StackLook.GhostValid, StackLook.Ghost( true ), "valid ghost" );
		check.Equal( StackLook.GhostInvalid, StackLook.Ghost( false ), "invalid ghost" );
		check.True( StackLook.Ghost( true ).a < 1f, "ghosts are translucent" );
		return check.Result();
	}
}
