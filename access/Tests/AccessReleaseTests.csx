/// <summary>Exercise the shared local primary latch without input injection or RPCs.</summary>
public static class AccessReleaseTests
{
	public static string Run()
	{
		var check = new AccessFixtureCheck();
		var press = new AccessPressLatch();
		check.True( !press.Start( true ), "equipping while held ignores repeated pressed" );
		press.End( true );
		check.True( press.Start( true ), "fresh press starts" );
		var first = press.Current;
		check.True( press.Accepts( first ) && !press.Accepts( Guid.Empty ), "receipt must match live id" );
		check.True( !press.Start( true ) && press.Current == first, "held heartbeat keeps id" );
		press.End( false );
		for ( var i = 0; i < 24; i++ )
			check.True( !press.Start( true ) && press.Current == Guid.Empty, "terminal result consumes hold" );
		check.True( !press.Accepts( first ) && press.End( true ) == Guid.Empty, "no late result or cancel after terminal" );
		check.True( press.Start( true ) && !press.Accepts( first ), "fresh hold ignores stale terminal" );
		var second = press.Current;
		check.True( press.End( false ) == second && second != Guid.Empty, "cancel sends live id" );
		check.True( press.End( false ) == Guid.Empty && !press.Start( true ), "holster and disable cannot cancel twice or restart" );
		press.End( true );
		check.True( !press.Start( false ) && !press.Start( true ), "down without press cannot become a new edge mid-hold" );
		press.End( true );
		check.True( press.Start( true ), "fresh press after cancellation" );
		var third = press.Current;
		check.True( press.End( true ) == third && !press.Accepts( third ), "physical release cancels exactly its own hold" );
		check.True( press.Start( true ) && press.Current != third, "immediate next physical press works" );
		return check.Result();
	}
}
