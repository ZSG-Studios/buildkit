/// <summary>
/// No-collide: in chain mode the weld itself has collision off, so a chain of 10 makes 10 welds and no
/// separate no-collide objects (one constraint per copy). Welded to the original, each copy also gets a
/// filter against the one before it (the first against the original). Without no-collide there are no
/// filters.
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
			// Chain + no-collide: one weld per copy, collision off, no filter.
			var request = StackFixture.Request( 10 );
			request.NoCollide = true;
			request.Weld = StackWeld.Chain;
			var job = StackFixture.Job( prop, request );
			StackFixture.Run( job );
			all.AddRange( job.Copies() );
			check.Equal( 10, Named( job.Copies(), "stack weld" ), "a chain of 10 makes 10 welds" );
			check.Equal( 0, Named( job.Copies(), "stack no collide" ), "and no separate no-collide" );
			for ( int i = 0; i < job.Copies().Count; i++ )
			{
				var copy = job.Copies()[i];
				var joint = copy.GetComponentInChildren<FixedJoint>( true );
				var expected = i == 0 ? prop : job.Copies()[i - 1];
				check.True( joint.IsValid() && !joint.EnableCollision, $"weld {i + 1} doesn't collide" );
				if ( joint.IsValid() ) check.Equal( expected, joint.Body, $"weld {i + 1} joins the one before" );
			}

			// Original + no-collide: the weld and the filter against the copy before.
			var original = StackFixture.Request( 3 );
			original.NoCollide = true;
			original.Weld = StackWeld.Original;
			var welded = StackFixture.Job( prop, original );
			StackFixture.Run( welded );
			all.AddRange( welded.Copies() );
			check.Equal( 3, Named( welded.Copies(), "stack weld" ), "welded to the original: a weld per copy" );
			check.Equal( 3, Named( welded.Copies(), "stack no collide" ), "and a no-collide per copy" );
			for ( int i = 0; i < welded.Copies().Count; i++ )
			{
				var copy = welded.Copies()[i];
				var filters = copy.GetComponentsInChildren<PhysicsFilter>( true ).ToList();
				check.Equal( 1, filters.Count, $"copy {i + 1} has one filter" );
				var expected = i == 0 ? prop : welded.Copies()[i - 1];
				if ( filters.Count == 1 )
				{
					check.Equal( expected, filters[0].Body, $"copy {i + 1} ignores the one before" );
					check.True( filters[0].GameObject.Tags.Has( "constraint" ), $"filter {i + 1} is a constraint" );
				}

				var joint = copy.GetComponentInChildren<FixedJoint>( true );
				check.True( joint.IsValid() && !joint.EnableCollision, $"weld {i + 1} to the original doesn't collide" );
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

	static int Named( IReadOnlyList<GameObject> copies, string name )
	{
		var n = 0;
		foreach ( var copy in copies )
		{
			foreach ( var child in copy.Children )
				if ( child.IsValid() && child.Name == name ) n++;
		}

		return n;
	}
}
