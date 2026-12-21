/// <summary>
/// The host forgets players who left: their request times and their undo markers (their undo history
/// left with them). Connected players and markers with no owner are kept; an empty player list or one
/// without the caller forgets nobody; pruning runs at most once every PruneInterval seconds.
/// </summary>
public static class AlignPruneTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var me = Connection.Local.Id;
			var gone = Guid.NewGuid();
			var connected = new HashSet<Guid> { me };

			// The rate window.
			var limit = new AlignRateLimit();
			limit.TryUse( me, 5f, 10 );
			limit.TryUse( gone, 5f, 10 );
			check.Equal( 2, limit.Players, "two players on record" );
			check.Equal( 1, limit.Prune( connected ), "the departed player is forgotten" );
			check.Equal( 1, limit.Count( me ), "the connected one is kept" );
			check.Equal( 1, limit.Players, "and is the only one left" );
			check.Equal( 0, limit.Count( gone ), "nothing left of the departed one" );

			// Through the host: Connection.All holds the local player.
			AlignServerHost.Rate().TryUse( gone, Time.Now, 10 );
			check.Equal( 1, AlignServerHost.PruneDeparted(), "the host forgets departed players" );
			check.Equal( 0, AlignServerHost.Rate().Count( gone ), "their times are gone" );

			// Undo markers.
			var box = scene.Box( new Vector3( 0, 0, 600 ) );
			var mine = AlignMover.Move( Connection.Local, box, box.WorldTransform );
			var theirs = AlignMover.Move( gone, box, box.WorldTransform );
			check.Equal( gone, theirs.OwnerId, "a marker belongs to the id it was made for" );
			var nobody = AlignMover.Move( null, box, box.WorldTransform );
			check.Equal( 1, AlignMover.PruneDeparted( Game.ActiveScene, connected ), "the departed player's marker is removed" );
			check.True( theirs.GameObject.IsDestroyed || !theirs.IsValid(), "it is the departed one" );
			check.True( mine.IsValid() && !mine.GameObject.IsDestroyed, "the connected player's marker stays" );
			check.True( nobody.IsValid() && !nobody.GameObject.IsDestroyed, "a marker with no owner stays" );

			// A player list that can't be trusted (empty, as in a game that hides Connection.All, or
			// missing the caller) forgets nobody, so earlier undo entries keep working.
			var empty = new HashSet<Guid>();
			var stranger = new HashSet<Guid> { Guid.NewGuid() };
			check.Equal( 0, AlignMover.PruneDeparted( Game.ActiveScene, empty ), "an empty list removes no markers" );
			check.Equal( 0, limit.Prune( empty ), "an empty list forgets no request times" );
			check.Equal( 1, limit.Count( me ), "the request times stay" );
			check.True( !AlignServerHost.Trusted( empty, null ), "an empty list isn't trusted" );
			check.True( !AlignServerHost.Trusted( null, null ), "a missing list isn't trusted" );
			check.True( !AlignServerHost.Trusted( stranger, Connection.Local ), "a list without the caller isn't trusted" );
			check.True( AlignServerHost.Trusted( connected, Connection.Local ), "a list with the caller is trusted" );
			check.True( AlignServerHost.Trusted( stranger, null ), "with no caller, any non-empty list is trusted" );

			var mineToo = AlignMover.Move( Connection.Local, box, box.WorldTransform );
			AlignServerHost.Rate().TryUse( me, Time.Now, 10 );
			check.Equal( 0, AlignServerHost.Prune( Game.ActiveScene, empty, Connection.Local ), "the host skips an empty list" );
			check.Equal( 0, AlignServerHost.Prune( Game.ActiveScene, stranger, Connection.Local ), "and a list without the caller" );
			check.True( mine.IsValid() && mineToo.IsValid() && !mineToo.GameObject.IsDestroyed, "so the caller's markers stay" );
			check.True( AlignServerHost.Rate().Count( me ) > 0, "and their request times stay" );

			// Pruning is scheduled, not run on every request.
			var clock = new AlignRateLimit();
			check.True( clock.PruneDue( 20f, 5f ), "the first request prunes" );
			check.True( !clock.PruneDue( 20f, 5f ), "the next one in the same moment doesn't" );
			check.True( !clock.PruneDue( 24.9f, 5f ), "nor one before the interval is over" );
			check.True( clock.PruneDue( 25f, 5f ), "once the interval is over it prunes again" );
			check.True( !clock.PruneDue( 26f, 5f ), "and waits again" );
			check.True( clock.PruneDue( 2f, 5f ), "a clock that went back (map change) prunes at once" );
			clock.Clear();
			check.True( clock.PruneDue( 2f, 5f ), "clearing starts the schedule over" );
			check.True( AlignRateLimit.PruneInterval > AlignRateLimit.Window, "the interval is longer than the rate window" );

			// A spent lane must not consume the pending prune or bypass caller accounting.
			AlignServerHost.Rate().Clear();
			var policy = AlignServerHost.Policy();
			var rateBefore = policy.MaxRequestsPerSecond;
			var timeBefore = policy.RequestsMsPerTick;
			var meter = AlignServerHost.Meter();
			policy.MaxRequestsPerSecond = 100;
			try
			{
				AlignServerHost.Rate().TryUse( gone, Time.Now, 100 );
				var waiting = AlignMover.Move( gone, box, box.WorldTransform );
				policy.RequestsMsPerTick = 2.0;
				meter.Clear();
				meter.Mark( Time.NowDouble, policy.RequestsMsPerTick );
				meter.Requests.ChargeMs( 2.0 );
				check.Equal( "align.refuse.server_busy", AlignHost.Hooks().Edit( Connection.Local ), "spent lane refuses" );
				check.Equal( 1, AlignServerHost.Rate().Count( me ), "busy request still counts against caller" );
				check.Equal( 1, AlignServerHost.Rate().Count( gone ), "busy request defers rate cleanup" );
				check.True( waiting.IsValid() && waiting.Listed, "busy request defers undo cleanup" );

				// Restore headroom without advancing the five-second prune interval.
				meter.Clear();
				check.Equal( null, AlignHost.Hooks().Edit( Connection.Local ), "first request admitted" );
				check.Equal( 0, AlignServerHost.Rate().Count( gone ), "and it forgot the departed player" );
				check.True( !waiting.IsValid() || waiting.GameObject.IsDestroyed, "deferred marker retired on recovery" );
				AlignServerHost.Rate().TryUse( gone, Time.Now, 100 );
				check.Equal( null, AlignHost.Hooks().Edit( Connection.Local ), "second request admitted" );
				check.Equal( 1, AlignServerHost.Rate().Count( gone ), "without pruning again in the same interval" );
			}
			finally
			{
				policy.MaxRequestsPerSecond = rateBefore;
				policy.RequestsMsPerTick = timeBefore;
				meter.Clear();
				AlignServerHost.Rate().Clear();
			}
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
