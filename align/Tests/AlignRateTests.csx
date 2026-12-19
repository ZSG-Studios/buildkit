/// <summary>
/// The per-player request rate limit: the one-second window itself, and the host refusing picks,
/// averages and actions over <see cref="AlignPolicy.MaxRequestsPerSecond"/> with "rate".
/// </summary>
public static class AlignRateTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var policy = AlignServerHost.Policy();
		try
		{
			// The window on its own, with explicit times.
			var limit = new AlignRateLimit();
			var me = Guid.NewGuid();
			var other = Guid.NewGuid();
			check.True( limit.TryUse( me, 10f, 2 ), "first request allowed" );
			check.True( limit.TryUse( me, 10.2f, 2 ), "second allowed" );
			check.True( !limit.TryUse( me, 10.4f, 2 ), "third in the same second refused" );
			check.Equal( 2, limit.Count( me ), "a refused request isn't recorded" );
			check.True( limit.TryUse( other, 10.4f, 2 ), "other players have their own window" );
			check.True( limit.TryUse( me, 11.05f, 2 ), "allowed once the first falls out of the window" );
			check.Equal( 2, limit.Count( me ), "old requests are dropped" );
			check.True( limit.TryUse( me, 11.1f, 0 ) && limit.TryUse( me, 11.1f, -1 ), "0 or less means no limit" );
			check.Equal( 2, limit.Count( me ), "unlimited requests aren't recorded" );
			check.True( limit.TryUse( me, 1f, 2 ), "times from a later clock (map change) are dropped" );
			check.Equal( 1, limit.Count( me ), "only the new one is left" );
			limit.Clear();
			check.Equal( 0, limit.Count( other ), "clear forgets everyone" );

			// Through the host hooks (the clock doesn't move during a test, so all of these are in one second).
			policy.MaxRequestsPerSecond = 3;
			AlignServerHost.Rate().Clear();
			var hooks = AlignHost.Hooks();
			var world = scene.World();
			var box = scene.Box( new Vector3( 0, 0, 400 ) );
			var start = box.WorldPosition;
			var set = new AlignConstructSet();

			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, world, Vector3.Zero, Vector3.Up ), "first pick" );
			check.Equal( "align.refuse.need_points", hooks.Average( Connection.Local, set ), "a refused average still counts" );
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, world, Vector3.One, Vector3.Up ), "third request" );
			check.Equal( "align.refuse.rate", AlignTestScene.Pick( set, AlignPickMode.HitPosition, world, Vector3.Up, Vector3.Up ), "fourth pick refused" );
			check.Equal( 2, set.Count, "the refused pick added nothing" );
			check.Equal( "align.refuse.rate", hooks.Average( Connection.Local, set ), "average refused" );
			check.Equal( 2, set.Count, "the refused average added nothing" );

			var nudge = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Target = box, Constructs = set, NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up };
			check.Equal( "align.refuse.rate", hooks.Act( Connection.Local, nudge ).Reason, "action refused" );
			check.Near( start, box.WorldPosition, 0.0001f, "the refused action didn't move the box" );
			check.Equal( 0, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "and made no undo marker" );
			check.Equal( 3, AlignServerHost.Rate().Count( Connection.Local.Id ), "three requests on record" );

			// Turning the limit off lets requests through again.
			policy.MaxRequestsPerSecond = 0;
			check.Equal( null, hooks.Act( Connection.Local, nudge ).Reason, "no limit: the action runs" );
			check.Near( start + Vector3.Up * 5, box.WorldPosition, 0.01f, "and moves the box" );
			check.True( policy.MaxRequestsPerSecond == 0 && new AlignPolicy().MaxRequestsPerSecond > 0, "the default policy has a limit" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
