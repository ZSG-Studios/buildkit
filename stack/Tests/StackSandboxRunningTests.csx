/// <summary>
/// Sandbox's limits while a stack runs: each step's copies are counted toward the owner's limits as they
/// are placed (not only when the stack ends), and each step places only what still fits, stopping when
/// the owner has filled the room by other means meanwhile.
/// </summary>
public static class StackSandboxRunningTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var maxProps = LimitsSystem.MaxPropsPerPlayer;
		var maxConstraints = LimitsSystem.MaxConstraints;
		StackJob job = null;

		try
		{
			var data = PlayerData.For( me );
			check.True( data is not null, "the local player has player data" );
			var used = StackSandboxLimits.Used( data, StackSandboxLimits.Props );
			var usedConstraints = StackSandboxLimits.Used( data, StackSandboxLimits.Constraints );

			// The room arithmetic.
			LimitsSystem.MaxPropsPerPlayer = used + 3;
			check.Equal( 3, StackSandboxLimits.RoomIn( data, prop, StackFixture.Request( 5 ), 5 ), "room for three props" );
			check.Equal( 2, StackSandboxLimits.RoomIn( data, prop, StackFixture.Request( 5 ), 2 ), "never more than wanted" );
			LimitsSystem.MaxConstraints = usedConstraints + 5;
			var welded = new StackRequest { Count = 3, Weld = StackWeld.Original, NoCollide = true };
			check.Equal( 2, StackSandboxLimits.RoomIn( data, prop, welded, 3 ), "two constraints a copy: room for two in five" );
			check.Equal( 0, StackSandboxLimits.RoomIn( null, prop, welded, 3 ), "no player data, no room" );
			LimitsSystem.MaxPropsPerPlayer = -1;
			LimitsSystem.MaxConstraints = -1;
			check.Equal( 4, StackSandboxLimits.RoomIn( data, prop, welded, 4 ), "no limits: all of them" );
			check.Equal( 4, StackSandboxLimits.Room( me, prop, welded, 4 ), "the host isn't limited" );

			// A running stack: the host stands in for a client that Sandbox limits.
			var state = StackServerHost.State();
			state.SandboxLimitsApply = ( Connection caller ) => true;
			var counted = new List<int>();
			state.CountCopies = ( Connection owner, List<GameObject> copies ) => counted.Add( copies.Count );
			LimitsSystem.MaxPropsPerPlayer = used + 4;

			job = StackServerHost.Begin( me, prop, new StackRequest { Count = 4, Freeze = true }, null, out var refusal );
			check.True( job is not null, $"a stack that fits starts ({refusal?.Reason})" );
			if ( job is null ) return check.Result();

			job.Step( 2 );
			check.Equal( 2, job.Copies().Count, "the first step places two" );
			check.Equal( 1, counted.Count, "and they are counted toward Sandbox's limits at once" );
			check.Equal( 2, counted.Count > 0 ? counted[0] : 0, "both of them, in one call" );
			check.True( !job.Done, "the stack is still running" );

			// Meanwhile the player fills the room by other means (here: the limit drops to one more).
			LimitsSystem.MaxPropsPerPlayer = used + 1;
			check.True( job.Step( 2 ), "the next step ends the stack" );
			check.Equal( 3, job.Copies().Count, "after placing only the one that still fits" );
			check.Equal( 2, counted.Count, "which is counted too" );

			// Nothing fits at all: the stack stops without placing.
			StackFixture.Destroy( job.Copies() );
			state.Queue.Clear();
			state.For( me ).Active = null;
			LimitsSystem.MaxPropsPerPlayer = used + 2;
			job = StackServerHost.Begin( me, prop, new StackRequest { Count = 2, Freeze = true }, null, out refusal );
			check.True( job is not null, $"another stack starts ({refusal?.Reason})" );
			if ( job is null ) return check.Result();
			LimitsSystem.MaxPropsPerPlayer = used;
			check.True( job.Step( 2 ), "with no room left the stack ends" );
			check.Equal( 0, job.Copies().Count, "having placed nothing" );
		}
		finally
		{
			LimitsSystem.MaxPropsPerPlayer = maxProps;
			LimitsSystem.MaxConstraints = maxConstraints;
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
