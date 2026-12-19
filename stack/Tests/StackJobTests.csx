/// <summary>
/// A job places its copies where the placement math says, a few per step, owned by the player, and
/// reports each copy and the end.
/// </summary>
public static class StackJobTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		var spawned = new List<GameObject>();
		var remaining = new List<int>();
		List<GameObject> finished = null;
		StackJob job = null;

		try
		{
			var request = StackFixture.Request( 5 );
			var expected = StackServerHost.Placements( prop, request );
			job = StackFixture.Job( prop, request, new StackJobEvents
			{
				Spawned = ( GameObject copy, int left ) => { spawned.Add( copy ); remaining.Add( left ); },
				Finished = ( List<GameObject> copies ) => finished = copies
			} );

			check.Equal( 5, job.Remaining(), "nothing placed before the first step" );
			check.True( !job.Step( 2 ), "not done after two" );
			check.Equal( 2, job.Copies().Count, "two placed in the first step" );
			check.Equal( 3, job.Remaining(), "three to go" );
			job.Step( 2 );
			check.Equal( 4, job.Copies().Count, "four after the second step" );
			check.True( job.Step( 2 ), "done after the third step" );
			check.Equal( 5, job.Copies().Count, "all five placed" );
			check.Equal( 0, job.Remaining(), "none to go" );
			check.True( job.Step( 2 ), "stepping a done job does nothing" );
			check.Equal( 5, job.Copies().Count, "still five" );

			check.Equal( 5, spawned.Count, "Spawned reported each copy" );
			check.Equal( "4,3,2,1,0", string.Join( ",", remaining ), "Spawned counted down" );
			check.Equal( 5, finished?.Count ?? -1, "Finished got every copy" );

			for ( int i = 0; i < job.Copies().Count; i++ )
			{
				var copy = job.Copies()[i];
				check.Near( expected[i].Position, copy.WorldPosition, 0.01f, $"copy {i + 1} position" );
				check.Near( 0f, expected[i].Rotation.Distance( copy.WorldRotation ), 0.01f, $"copy {i + 1} rotation" );
				check.Equal( Model.Cube, copy.GetComponent<Prop>()?.Model, $"copy {i + 1} model" );
				check.Equal( Connection.Local, copy.GetComponent<Ownable>()?.Owner, $"copy {i + 1} owner" );
				check.True( copy.Tags.Has( "removable" ), $"copy {i + 1} is removable" );
				check.True( copy.GetComponent<Rigidbody>().IsValid(), $"copy {i + 1} has a body" );
				check.True( copy.GetComponent<Collider>().IsValid(), $"copy {i + 1} has a collider" );
			}

			var zero = StackFixture.Job( prop, StackFixture.Request( 3 ) );
			check.True( !zero.Step( 0 ), "a step of 0 doesn't finish the job" );
			check.Equal( 0, zero.Copies().Count, "a step of 0 places nothing: the job waits" );
			zero.Step( 1 );
			check.Equal( 1, zero.Copies().Count, "a step of 1 places one" );
			StackFixture.Run( zero );
			StackFixture.Destroy( zero.Copies() );
		}
		finally
		{
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
