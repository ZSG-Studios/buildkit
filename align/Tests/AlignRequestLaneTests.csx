/// <summary>
/// The request lane's time cap (<see cref="AlignPolicy.RequestsMsPerTick"/>), on a driven clock:
/// once a step has spent the cap its next requests are refused "server_busy" — below the seam
/// through <see cref="AlignServerHost.Admit"/>, and end to end through the hooks, where a refused
/// action moves nothing and isn't measured. A step's first request always runs, a new stamp starts
/// a fresh window, and 0 lifts the cap (the lane only measures).
/// </summary>
public static class AlignRequestLaneTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var policy = AlignServerHost.Policy();
		var rate = AlignServerHost.Rate();
		var meter = AlignServerHost.Meter();
		var now = new double[] { 1000 };
		var clock = AlignClock.State();
		var savedTime = policy.RequestsMsPerTick;
		var savedRate = policy.MaxRequestsPerSecond;
		var savedStep = policy.MaxRequestsPerTickTotal;
		var savedOverride = clock.Override;
		var scene = new AlignTestScene();
		var owner = Guid.NewGuid();

		try
		{
			// The time cap on (the scene turned the other request limits off), and a clock the test moves by hand.
			policy.RequestsMsPerTick = 2.0;
			rate.Clear();
			meter.Clear();
			AlignOwners.State().Simulated.Add( owner );
			clock.Override = () => now[0];

			// Below the seam, on a stamp of its own: 1.5 ms of the 2 ms window leaves time, the next
			// 1 ms spends the cap, and the step's requests are refused from then on. A new stamp
			// starts a fresh window whose first request always runs, whatever the last one spent.
			check.True( meter.HasTime( 5000.0, 2.0 ), "a step whose window hasn't opened has all of its time" );
			check.Equal( null, AlignServerHost.Admit( owner, 5000.0, 100f ), "the first request of a step is admitted" );
			var mark = meter.Mark( 5000.0, policy.RequestsMsPerTick );
			now[0] += 1.5;
			meter.Charge( mark );
			check.Equal( 1.5, meter.Requests.Spent, "the window holds the charged 1.5 ms" );
			check.True( meter.HasTime( 5000.0, 2.0 ), "1.5 of 2 ms leaves time for another request" );
			check.Equal( null, AlignServerHost.Admit( owner, 5000.0, 100f ), "which is admitted" );
			mark = meter.Mark( 5000.0, policy.RequestsMsPerTick );
			now[0] += 1.0;
			meter.Charge( mark );
			check.True( !meter.HasTime( 5000.0, 2.0 ), "the step has spent its cap" );
			check.Equal( "align.refuse.server_busy", AlignServerHost.Admit( owner, 5000.0, 100f ), "a request past the cap is refused server_busy" );
			check.True( meter.HasTime( 5001.0, 2.0 ), "a new stamp has all of its time again" );
			check.Equal( null, AlignServerHost.Admit( owner, 5001.0, 100f ), "and its first request always runs" );
			check.True( meter.HasTime( 5000.0, 0.0 ), "0 lifts the cap" );

			// Through the hooks, on the frame's own stamp: a seeded window that has spent the cap
			// refuses the next request. A refused action moves nothing and isn't measured.
			now[0] = 2000;
			meter.Clear();
			var box = scene.Box( new Vector3( 0, 1100, 400 ) );
			var nudge = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Target = box, Constructs = new AlignConstructSet(), NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up };
			var before = box.WorldPosition;
			mark = meter.Mark( Time.NowDouble, policy.RequestsMsPerTick );
			now[0] += 2.5;
			meter.Charge( mark );
			check.Equal( "align.refuse.server_busy", AlignHost.Hooks().Act( Connection.Local, nudge ).Reason, "the frame has spent the cap: the action is refused" );
			check.True( ( box.WorldPosition - before ).Length < 0.001f, "a refused action moves nothing" );
			check.Equal( 1L, meter.Measured, "a refused action isn't measured (only the seeded spend is)" );
			check.Equal( 1, meter.Requests.Items, "and it takes no item of the window" );

			policy.RequestsMsPerTick = 0;
			check.Equal( null, AlignHost.Hooks().Act( Connection.Local, nudge ).Reason, "0 lifts the cap: the action runs" );
			check.True( ( box.WorldPosition - before ).Length > 4.9f, "the nudge moved the prop up" );
			check.Equal( 2L, meter.Measured, "the admitted action is measured" );
		}
		finally
		{
			clock.Override = savedOverride;
			policy.RequestsMsPerTick = savedTime;
			policy.MaxRequestsPerSecond = savedRate;
			policy.MaxRequestsPerTickTotal = savedStep;
			meter.Clear();
			rate.Clear();
			AlignOwners.Clear();
			scene.Clean();
		}

		return check.Result();
	}
}
