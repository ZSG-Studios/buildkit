/// <summary>
/// Every admitted request is timed: one move and one model-point (bone) pick each record their
/// milliseconds in <see cref="AlignServerHost.Meter"/>'s measure-only "Requests" lane and in the
/// slowest of their kind. The numbers are reported, not asserted (they depend on the machine).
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
			check.True( lane.LimitMs == 0 && lane.Within( 0 ), "the lane only measures" );

			// The worst of a few more model-point picks, for the README's bound.
			for ( var i = 0; i < 16; i++ )
			{
				AlignTestScene.Pick( new AlignConstructSet(), i % 2 == 0 ? AlignPickMode.Bone : AlignPickMode.Attachment, citizen, hit + Vector3.Up * i, Vector3.Forward );
			}
			for ( var i = 0; i < 16; i++ )
			{
				AlignHost.Hooks().Act( Connection.Local, nudge );
			}

			Log.Info( $"align: request cost, slowest move {meter.LargestActMs:0.###} ms, slowest model-point pick {meter.LargestModelPointMs:0.###} ms, slowest request {meter.LargestMs:0.###} ms, {lane.Items} requests in the step took {lane.Spent:0.###} ms" );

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
}
