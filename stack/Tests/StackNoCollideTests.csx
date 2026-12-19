/// <summary>
/// No-collide filters each copy against the one before it (the first against the original), and
/// welds made with it don't collide either.
/// </summary>
public static class StackNoCollideTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		var all = new List<GameObject>();

		try
		{
			var request = StackFixture.Request( 3 );
			request.NoCollide = true;
			request.Weld = StackWeld.Chain;
			var job = StackFixture.Job( prop, request );
			StackFixture.Run( job );
			all.AddRange( job.Copies() );

			for ( int i = 0; i < job.Copies().Count; i++ )
			{
				var copy = job.Copies()[i];
				var filters = copy.GetComponentsInChildren<PhysicsFilter>( true ).ToList();
				check.Equal( 1, filters.Count, $"copy {i + 1} has one filter" );
				var expected = i == 0 ? prop : job.Copies()[i - 1];
				if ( filters.Count == 1 )
				{
					check.Equal( expected, filters[0].Body, $"copy {i + 1} ignores the one before" );
					check.True( filters[0].GameObject.Tags.Has( "constraint" ), $"filter {i + 1} is a constraint" );
				}

				var joint = copy.GetComponentInChildren<FixedJoint>( true );
				check.True( joint.IsValid() && !joint.EnableCollision, $"weld {i + 1} doesn't collide" );
			}

			var plain = StackFixture.Job( prop, StackFixture.Request( 2 ) );
			StackFixture.Run( plain );
			all.AddRange( plain.Copies() );
			foreach ( var copy in plain.Copies() )
				check.Equal( 0, copy.GetComponentsInChildren<PhysicsFilter>( true ).Count(), "no filters without no-collide" );
		}
		finally
		{
			StackFixture.Destroy( all );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
