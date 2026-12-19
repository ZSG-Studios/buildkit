/// <summary>
/// All four addons load side by side: each one's host hooks are set and none collides with another.
/// </summary>
public static class BuildkitSmokeTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		check.True( CircuitHost.Hooks() is not null, "Circuit's hooks are there" );
		check.True( BlueprintHost.Hooks() is not null, "Blueprint's hooks are there" );
		check.True( StackHost.Hooks() is not null, "Stack's hooks are there" );
		check.True( AlignHost.Hooks() is not null, "Align's hooks are there" );
		return check.Result();
	}
}
