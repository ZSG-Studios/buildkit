/// <summary>
/// Chain welds each copy to the one before it (the first to the original), Original welds every copy to
/// the original, None adds no welds. Welds are rigid, owned, tagged constraints on the copy.
/// </summary>
public static class StackWeldTests
{
	static List<FixedJoint> Joints( GameObject copy ) => copy.GetComponentsInChildren<FixedJoint>( true ).ToList();

	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		var all = new List<GameObject>();

		try
		{
			var chainRequest = StackFixture.Request( 3 );
			chainRequest.Weld = StackWeld.Chain;
			var chain = StackFixture.Job( prop, chainRequest );
			StackFixture.Run( chain );
			all.AddRange( chain.Copies() );
			for ( int i = 0; i < chain.Copies().Count; i++ )
			{
				var joints = Joints( chain.Copies()[i] );
				check.Equal( 1, joints.Count, $"chain copy {i + 1} has one weld" );
				if ( joints.Count != 1 ) continue;

				var expected = i == 0 ? prop : chain.Copies()[i - 1];
				check.Equal( expected, joints[0].Body, $"chain copy {i + 1} is welded to the one before" );
				check.Near( 0f, joints[0].LinearFrequency, 0.001f, $"chain weld {i + 1} is rigid" );
				check.True( joints[0].GameObject.Tags.Has( "constraint" ), $"chain weld {i + 1} is a constraint" );
				check.Equal( Connection.Local, joints[0].GameObject.GetComponent<Ownable>()?.Owner, $"chain weld {i + 1} is owned" );
				check.True( joints[0].EnableCollision, $"chain weld {i + 1} still collides without no-collide" );
			}

			var originalRequest = StackFixture.Request( 3 );
			originalRequest.Weld = StackWeld.Original;
			var original = StackFixture.Job( prop, originalRequest );
			StackFixture.Run( original );
			all.AddRange( original.Copies() );
			foreach ( var copy in original.Copies() )
			{
				var joints = Joints( copy );
				check.Equal( 1, joints.Count, "original-mode copy has one weld" );
				if ( joints.Count == 1 ) check.Equal( prop, joints[0].Body, "original-mode copy is welded to the original" );
			}

			var none = StackFixture.Job( prop, StackFixture.Request( 2 ) );
			StackFixture.Run( none );
			all.AddRange( none.Copies() );
			foreach ( var copy in none.Copies() )
				check.Equal( 0, Joints( copy ).Count, "no welds without weld" );

			// Removing a copy removes its weld with it.
			var first = chain.Copies()[1];
			var weld = Joints( first ).FirstOrDefault()?.GameObject;
			first.DestroyImmediate();
			check.True( !weld.IsValid(), "a copy's weld goes with it" );
		}
		finally
		{
			StackFixture.Destroy( all );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
