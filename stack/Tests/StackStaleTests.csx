/// <summary>
/// A stack nothing will step again (its original is gone, as after a map change that took the queue
/// runner with it) doesn't leave its player busy: the next request stops it. Starting a stack makes sure
/// the scene has a queue runner even when the request is refused.
/// </summary>
public static class StackStaleTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var gone = StackFixture.Prop();
		var prop = StackFixture.Prop( StackFixture.Origin + new Vector3( 300, 0, 0 ), Rotation.Identity );
		var scene = prop.Scene;
		StackJob stale = null;

		try
		{
			stale = StackServerHost.Begin( me, gone, StackFixture.Request( 3 ), null, out var refusal );
			check.True( stale is not null, $"a stack starts ({refusal?.Reason})" );
			if ( stale is null ) return check.Result();

			var player = StackServerHost.State().For( me );
			check.True( player.IsBusy(), "its player is busy" );
			check.True( !StackServerHost.ReleaseStale( player, scene ), "a live stack isn't released" );

			// Nothing steps it (no runner), and its original goes away.
			StackFixture.Destroy( gone );
			check.True( player.IsBusy(), "the player is still marked busy" );

			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), Time.Now + 1f )?.Reason, "the next stack isn't refused as busy" );
			check.True( stale.Done, "the stale stack was stopped" );
			check.True( !player.IsBusy(), "and the player is free" );

			// A refused start still makes the runner, so a stack left in the queue is stepped.
			foreach ( var runner in scene.GetAll<StackQueueRunner>().ToList() ) runner.GameObject.DestroyImmediate();
			check.True( !scene.GetAll<StackQueueRunner>().Any(), "no queue runner" );
			StackServerHost.Policy().MaxPerStack = 1;
			check.Equal( "stack.refuse.limit", StackServerHost.Start( me, prop, StackFixture.Request( 2 ), null )?.Reason, "a refused start" );
			check.True( scene.GetAll<StackQueueRunner>().Any(), "still makes the queue runner" );
		}
		finally
		{
			if ( stale is not null ) StackFixture.Destroy( stale.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( gone );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
