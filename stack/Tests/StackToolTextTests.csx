/// <summary>
/// The tool cycles directions in order, and its hints name the current direction and whether a stack
/// is still being placed.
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
		var hints = new HashSet<string>();
		for ( int i = 0; i < 6; i++ )
		{
			seen.Add( direction );
			hints.Add( StackToolText.DirectionHint( direction ) );
			check.True( StackToolText.DirectionHint( direction ).StartsWith( "#stack.hint.direction." ), $"{direction} has a hint phrase" );
			direction = StackToolText.Next( direction );
		}
		check.Equal( 6, seen.Count, "cycling visits all six directions" );
		check.Equal( 6, hints.Count, "each direction has its own hint" );
		check.Equal( "#stack.hint.direction.front", StackToolText.DirectionHint( StackDirection.Front ), "front hint" );

		check.Equal( "#stack.hint.stack", StackToolText.StackHint( 0 ), "stack when nothing is pending" );
		check.Equal( "#stack.hint.stacking", StackToolText.StackHint( 3 ), "wait while a stack is placed" );

		check.Equal( "12/40", StackToolText.Progress( 28, 40 ), "progress is placed out of the whole stack" );
		check.Equal( "0/3", StackToolText.Progress( 3, 3 ), "nothing placed yet" );
		check.Equal( null, StackToolText.Progress( 0, 40 ), "no readout once nothing is pending" );
		check.Equal( null, StackToolText.Progress( 5, 0 ), "no readout without a total" );
		check.Equal( "0/3", StackToolText.Progress( 9, 3 ), "never a negative count" );

		return check.Result();
	}
}
