/// <summary>
/// A full upward stack matches its preview across batches, with each frozen copy welded to its predecessor.
/// </summary>
public static class StackRotatedChainTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var prop = StackFixture.Prop();
		StackJob job = null;
		StackJob excess = null;

		try
		{
			const int count = 20;
			StackServerHost.Policy().MaxPerStack = count;
			var request = StackFixture.Request( count + 1 );
			request.Layout.Direction = StackDirection.Up;
			request.Layout.Rotation = new Angles( 0, 15, 0 );
			request.Layout.RotatePerItem = true;
			request.Freeze = true;
			request.Weld = StackWeld.Chain;

			excess = StackServerHost.Begin( Connection.Local, prop, request, null, out var refusal );
			check.True( excess is null, "21 copies are refused" );
			check.Equal( "stack.refuse.limit", refusal?.Reason, "per-stack refusal phrase" );
			check.Equal( "20", refusal?.Tokens?["max"], "refusal names the limit" );
			if ( excess is not null ) return check.Result();

			request.Count = count;
			var bounds = StackSource.Bounds( prop );
			// This direct host workload still compares all 20 transforms, beyond the player's 10 ghosts.
			var preview = StackPlacement.PlaceAll( request.Layout, prop.WorldTransform, bounds, count );
			check.Equal( count, preview.Count, "all copies previewed" );
			job = StackServerHost.Begin( Connection.Local, prop, request, null, out var denied );
			check.True( job is not null, $"20 copies allowed ({denied?.Reason})" );
			if ( job is null ) return check.Result();

			StackFixture.Run( job, perStep: 3 );
			var copies = job.Copies();
			check.True( job.Done, "chain completed" );
			check.Equal( count, copies.Count, "full chain spawned" );
			for ( int i = 0; i < Math.Min( copies.Count, preview.Count ); i++ )
			{
				var copy = copies[i];
				var actual = copy.WorldTransform;
				var label = $"copy {i + 1}";
				check.Near( preview[i].Position, actual.Position, 0.01f, $"{label} preview position" );
				check.Near( preview[i].Rotation.Forward, actual.Rotation.Forward, 0.001f, $"{label} preview forward" );
				check.Near( preview[i].Rotation.Up, actual.Rotation.Up, 0.001f, $"{label} preview up" );
				check.Near( preview[i].Scale, actual.Scale, 0.001f, $"{label} preview scale" );
				check.Near( StackFixture.Origin + Vector3.Up * bounds.Size.z * (i + 1), actual.Position, 0.01f, $"{label} upward spacing" );
				check.Near( Rotation.FromYaw( 15 * (i + 1) ).Forward, actual.Rotation.Forward, 0.001f, $"{label} cumulative yaw" );
				check.True( copy.GetComponent<Rigidbody>()?.MotionEnabled == false, $"{label} frozen" );
				var joints = copy.GetComponentsInChildren<FixedJoint>( true ).ToList();
				check.Equal( 1, joints.Count, $"{label} has one weld" );
				if ( joints.Count == 1 )
					check.Equal( i == 0 ? prop : copies[i - 1], joints[0].Body, $"{label} welded to predecessor" );
			}
		}
		finally
		{
			if ( excess is not null ) StackFixture.Destroy( excess.Copies() );
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
