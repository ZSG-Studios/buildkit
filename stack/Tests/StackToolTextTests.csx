/// <summary>
/// The tool cycles directions in order and names each with a phrase.
/// </summary>
public static class StackToolTextTests
{
	public static string Run()
	{
		var check = new StackCheck();
		check.Equal( StackDirection.Down, StackToolText.Next( StackDirection.Up ), "up to down" );
		check.Equal( StackDirection.Right, StackToolText.Next( StackDirection.Left ), "left to right" );
		check.Equal( StackDirection.Up, StackToolText.Next( StackDirection.Right ), "right wraps to up" );

		var direction = StackDirection.Up;
		var seen = new HashSet<StackDirection>();
		for ( int i = 0; i < 6; i++ )
		{
			seen.Add( direction );
			check.True( StackToolText.DirectionKey( direction ).StartsWith( "stack.direction." ), $"{direction} has a phrase" );
			direction = StackToolText.Next( direction );
		}
		check.Equal( 6, seen.Count, "cycling visits all six directions" );
		check.Equal( "stack.direction.front", StackToolText.DirectionKey( StackDirection.Front ), "front phrase" );

		return check.Result();
	}
}
