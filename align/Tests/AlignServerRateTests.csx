/// <summary>
/// The server-wide cap per step (<see cref="AlignPolicy.MaxRequestsPerTickTotal"/>), driven below the
/// request layer with 64 simulated owners: only 8 requests of one step get in and the rest are
/// refused "server_busy"; the per-player limit still applies on top; a refused "rate" request takes
/// no server slot; the hooks refuse with "server_busy" too; and pruning keeps simulated owners until
/// they leave the seam.
/// </summary>
public static class AlignServerRateTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var policy = AlignServerHost.Policy();
		var rate = AlignServerHost.Rate();
		var seam = AlignOwners.State();
		var perSecond = policy.MaxRequestsPerSecond;
		var perStep = policy.MaxRequestsPerTickTotal;
		try
		{
			// The step count on its own.
			var limit = new AlignRateLimit();
			check.True( limit.TryUseStep( 1.0, 2 ) && limit.TryUseStep( 1.0, 2 ), "two requests fit in a step of two" );
			check.True( !limit.TryUseStep( 1.0, 2 ), "the third in the same step is refused" );
			check.Equal( 2, limit.StepCount, "a refused request isn't counted" );
			check.True( limit.TryUseStep( 1.02, 2 ), "a new step starts a new count" );
			check.Equal( 1, limit.StepCount, "with only the new request in it" );
			check.True( limit.TryUseStep( 1.02, 0 ) && limit.TryUseStep( 1.02, -1 ), "0 or less means no limit" );
			check.Equal( 1, limit.StepCount, "unlimited requests aren't counted" );
			limit.Clear();
			check.Equal( 0, limit.StepCount, "clear forgets the step" );

			// 64 owners each send 10 requests in one step.
			policy.MaxRequestsPerSecond = 10;
			policy.MaxRequestsPerTickTotal = 8;
			rate.Clear();
			var owners = new List<Guid>();
			for ( var i = 0; i < 64; i++ )
			{
				var id = Guid.NewGuid();
				owners.Add( id );
				seam.Simulated.Add( id );
			}

			var step = 5000.0;
			var now = 100f;
			var accepted = 0;
			var busy = 0;
			var other = 0;
			foreach ( var owner in owners )
			{
				for ( var i = 0; i < 10; i++ )
				{
					var reason = AlignServerHost.Admit( owner, step, now );
					if ( reason is null ) accepted++;
					else if ( reason == "align.refuse.server_busy" ) busy++;
					else other++;
				}
			}

			check.Equal( 8, accepted, "8 requests get in that step" );
			check.Equal( 632, busy, "every other one is refused as server busy" );
			check.Equal( 0, other, "nothing is refused for another reason" );
			check.Equal( 8, rate.StepCount, "the step holds 8" );
			check.Equal( 10, rate.Count( owners[0] ), "every request under the player's limit counts toward it" );
			check.Equal( 10, rate.Count( owners[63] ), "even the ones the server refused" );

			// The per-player limit still applies in the next step.
			var next = step + 0.02;
			check.Equal( "align.refuse.rate", AlignServerHost.Admit( owners[0], next, now + 0.02f ), "an owner who sent 10 this second is refused next step" );
			check.True( rate.Step == step && rate.StepCount == 8, "the rate refusal took no server slot (the count is still the last step's)" );
			var fresh = Guid.NewGuid();
			seam.Simulated.Add( fresh );
			check.Equal( null, AlignServerHost.Admit( fresh, next, now + 0.02f ), "a player with requests left gets in next step" );
			check.Equal( 1, rate.StepCount, "and counts in the new step" );
			check.Equal( null, AlignServerHost.Admit( owners[0], step + 1.1, now + 1.1f ), "a second later the owner gets in again" );
			check.Equal( "align.refuse.unavailable", AlignServerHost.Admit( Guid.Empty, step + 1.1, now + 1.1f ), "no player, no request" );

			// Pruning keeps the simulated owners, and drops them once they leave the seam.
			check.Equal( 65, rate.Players, "65 owners on record" );
			check.Equal( 0, AlignServerHost.PruneDeparted(), "simulated owners count as connected" );
			check.Equal( 65, rate.Players, "so all are kept" );
			for ( var i = 0; i < 16; i++ ) seam.Simulated.Remove( owners[i] );
			check.Equal( 16, AlignServerHost.PruneDeparted(), "the 16 that left are forgotten" );
			check.Equal( 0, rate.Count( owners[0] ), "their times are gone" );
			check.True( rate.Count( owners[20] ) > 0, "the others' times stay" );

			// Through the hooks: the same step refuses the local player as server busy.
			rate.Clear();
			policy.MaxRequestsPerSecond = 0;
			policy.MaxRequestsPerTickTotal = 2;
			var hooks = AlignHost.Hooks();
			check.Equal( null, hooks.Edit( Connection.Local ), "first request in the step" );
			check.Equal( null, hooks.Edit( Connection.Local ), "second request in the step" );
			check.Equal( "align.refuse.server_busy", hooks.Edit( Connection.Local ), "the third is refused (the clock doesn't move during a test)" );
			policy.MaxRequestsPerTickTotal = 0;
			check.Equal( null, hooks.Edit( Connection.Local ), "0 lifts the cap" );
		}
		finally
		{
			policy.MaxRequestsPerSecond = perSecond;
			policy.MaxRequestsPerTickTotal = perStep;
			rate.Clear();
			AlignOwners.Clear();
		}

		return check.Result();
	}
}
