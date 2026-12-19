/// <summary>
/// Freeze stops every copy's body; without it the copies can move.
/// </summary>
public static class StackFreezeTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		var all = new List<GameObject>();

		try
		{
			var frozenRequest = StackFixture.Request( 3 );
			frozenRequest.Freeze = true;
			var frozen = StackFixture.Job( prop, frozenRequest );
			StackFixture.Run( frozen );
			all.AddRange( frozen.Copies() );
			foreach ( var copy in frozen.Copies() )
				check.True( copy.GetComponent<Rigidbody>()?.MotionEnabled == false, "frozen copy doesn't move" );

			var loose = StackFixture.Job( prop, StackFixture.Request( 2 ) );
			StackFixture.Run( loose );
			all.AddRange( loose.Copies() );
			foreach ( var copy in loose.Copies() )
				check.True( copy.GetComponent<Rigidbody>()?.MotionEnabled == true, "unfrozen copy can move" );
		}
		finally
		{
			StackFixture.Destroy( all );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
