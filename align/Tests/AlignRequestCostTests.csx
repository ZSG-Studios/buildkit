/// <summary>
/// Every admitted request is timed: one move, one average and one model-point (bone) pick each
/// record their milliseconds in <see cref="AlignServerHost.Meter"/>'s "Requests" lane and in the
/// slowest of their kind. After warming each kind, the test measures its warm cost (the cheapest of
/// a few runs, which is stable) and asserts a later run stays within about three times that, so a
/// request that becomes disproportionately slow fails without the bound flaking on a slower machine
/// or a garbage-collection pause. The absolute numbers are still only reported (they depend on the
/// machine).
/// </summary>
public static class AlignRequestCostTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var meter = AlignServerHost.Meter();
		try
		{
			meter.Clear();
			var lane = meter.Requests;
			check.Equal( "Requests", lane.Name, "the lane is named Requests" );

			var box = scene.Box( new Vector3( 0, 1100, 400 ) );
			var nudge = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Target = box, Constructs = new AlignConstructSet(), NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up };
			check.Equal( null, AlignHost.Hooks().Act( Connection.Local, nudge ).Reason, "the move runs" );
			check.Equal( 1L, meter.Measured, "the move was measured" );
			check.Equal( 1, lane.Items, "and charged to this step's window" );
			check.True( lane.LargestItemMs >= 0 && Math.Abs( meter.LargestActMs - lane.LargestItemMs ) < 0.000001, "it is the slowest action so far" );
			var move = meter.LargestActMs;

			var citizen = scene.Citizen( new Vector3( 0, 1200, 0 ) );
			var hit = citizen.GetBounds().Center;
			check.Equal( null, AlignTestScene.Pick( new AlignConstructSet(), AlignPickMode.Bone, citizen, hit, Vector3.Forward ), "the bone pick runs" );
			check.Equal( 2L, meter.Measured, "the pick was measured" );
			check.Equal( 2, lane.Items, "both are in this step's window" );
			check.True( meter.LargestModelPointMs >= 0 && lane.LargestItemMs + 0.000001 >= meter.LargestModelPointMs, "the lane's slowest covers the pick" );
			check.True( Math.Abs( lane.LargestItemMs - Math.Max( move, meter.LargestModelPointMs ) ) < 0.000001, "the lane's slowest is the slower of the two" );
			check.True( lane.LimitMs == 0 && lane.Within( 0 ), "the lane measures only while the test has the caps off" );

			// Warm cost of each kind: a few unmeasured runs, then the cheapest of five, then a later
			// batch that has to stay within about three times that. Each request is admitted (the
			// scene has the caps off), so every one is timed and charged to the same window.
			var set = new AlignConstructSet();
			AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 0, 1200, 400 ), Vector3.Up );
			AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 10, 1200, 400 ), Vector3.Up );
			AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 20, 1200, 400 ), Vector3.Up );

			for ( var i = 0; i < 3; i++ ) AlignHost.Hooks().Act( Connection.Local, nudge );
			var actWarm = Cheapest( 5, () => AlignHost.Hooks().Act( Connection.Local, nudge ) );

			for ( var i = 0; i < 3; i++ ) AlignTestScene.Pick( new AlignConstructSet(), AlignPickMode.Bone, citizen, hit, Vector3.Forward );
			var pickWarm = Cheapest( 5, () => AlignTestScene.Pick( new AlignConstructSet(), AlignPickMode.Bone, citizen, hit + Vector3.Up, Vector3.Forward ) );

			for ( var i = 0; i < 3; i++ ) AlignHost.Hooks().Average( Connection.Local, set );
			var averageWarm = Cheapest( 5, () => AlignHost.Hooks().Average( Connection.Local, set ) );

			var actLater = Cheapest( 5, () => AlignHost.Hooks().Act( Connection.Local, nudge ) );
			var pickLater = Cheapest( 5, () => AlignTestScene.Pick( new AlignConstructSet(), AlignPickMode.Bone, citizen, hit + Vector3.Up * 2f, Vector3.Forward ) );
			var averageLater = Cheapest( 5, () => AlignHost.Hooks().Average( Connection.Local, set ) );

			check.True( actLater <= actWarm * 3 + 0.05, $"an action stays within about three times its warm cost (later {actLater:0.###} ms, warm {actWarm:0.###} ms)" );
			check.True( pickLater <= pickWarm * 3 + 0.05, $"a model-point pick stays within about three times its warm cost (later {pickLater:0.###} ms, warm {pickWarm:0.###} ms)" );
			check.True( averageLater <= averageWarm * 3 + 0.1, $"an average stays within about three times its warm cost (later {averageLater:0.###} ms, warm {averageWarm:0.###} ms)" );

			// The worst of a few more model-point picks, for the README's bound.
			for ( var i = 0; i < 10; i++ )
			{
				AlignTestScene.Pick( new AlignConstructSet(), i % 2 == 0 ? AlignPickMode.Bone : AlignPickMode.Attachment, citizen, hit + Vector3.Up * i, Vector3.Forward );
			}

			check.True( Math.Abs( lane.LargestItemMs - meter.LargestMs ) < 0.000001, "the window's slowest request is the slowest measured" );
			check.True( Math.Abs( meter.LargestMs - Math.Max( Math.Max( meter.LargestActMs, meter.LargestModelPointMs ), meter.LargestAverageMs ) ) < 0.000001, "and it is the slowest of the kinds" );
			check.Equal( 51, lane.Items, "51 requests share the step's window" );
			check.Equal( 51L, meter.Measured, "and every one was measured" );

			Log.Info( $"align: request cost, slowest move {meter.LargestActMs:0.###} ms, slowest model-point pick {meter.LargestModelPointMs:0.###} ms, slowest average {meter.LargestAverageMs:0.###} ms, slowest request {meter.LargestMs:0.###} ms, {lane.Items} requests in the step took {lane.Spent:0.###} ms" );

			meter.Clear();
			check.Equal( 0L, meter.Measured, "clear forgets the measurements" );
		}
		finally
		{
			meter.Clear();
			scene.Clean();
		}

		return check.Result();
	}

	/// <summary>
	/// Runs <paramref name="reps"/> requests, timing each with <see cref="AlignClock"/> (never a
	/// stopwatch of our own), and returns the cheapest run in milliseconds — the most stable
	/// estimate of a kind's warm cost, and the baseline the three-times bound is asserted against.
	/// </summary>
	static double Cheapest( int reps, System.Func<object> request )
	{
		var cheapest = double.MaxValue;
		for ( var i = 0; i < reps; i++ )
		{
			var started = AlignClock.Now();
			request();
			var cost = AlignClock.Now() - started;
			if ( cost < cheapest ) cheapest = cost;
		}

		return cheapest;
	}
}
