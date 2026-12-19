/// <summary>
/// A whole stack must fit under Sandbox's own per-player limits (props, explosives, ragdolls,
/// constraints), which apply in multiplayer to everyone but the host. The refusal names the limit and
/// the room left.
/// </summary>
public static class StackSandboxLimitsTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var maxProps = LimitsSystem.MaxPropsPerPlayer;
		var maxConstraints = LimitsSystem.MaxConstraints;

		try
		{
			// The arithmetic.
			check.Equal( null, StackSandboxLimits.Over( StackSandboxLimits.Props, 10, 7, 3 ), "exactly filling the limit fits" );
			var over = StackSandboxLimits.Over( StackSandboxLimits.Props, 10, 7, 4 );
			check.Equal( "stack.refuse.server_limit", over?.Reason, "one past the limit is refused" );
			check.Equal( "#limit.props", over?.Tokens?["category"], "the refusal names Sandbox's category" );
			check.Equal( "10", over?.Tokens?["max"], "and the limit" );
			check.Equal( "3", over?.Tokens?["left"], "and the room left" );
			check.Equal( "0", StackSandboxLimits.Over( StackSandboxLimits.Props, 10, 12, 1 )?.Tokens?["left"], "no room is 0, never negative" );
			check.Equal( null, StackSandboxLimits.Over( StackSandboxLimits.Props, -1, 1000, 1000 ), "below zero is no limit" );
			check.Equal( null, StackSandboxLimits.Over( StackSandboxLimits.Props, 0, 0, 0 ), "adding nothing always fits" );
			check.True( StackSandboxLimits.Over( StackSandboxLimits.Props, 0, 0, 1 ) is not null, "a limit of 0 allows none" );

			var request = StackFixture.Request( 4 );
			check.Equal( 0, StackSandboxLimits.ConstraintsPerCopy( request ), "no weld, no no-collide: no constraints" );
			request.Weld = StackWeld.Chain;
			check.Equal( 1, StackSandboxLimits.ConstraintsPerCopy( request ), "a weld per copy" );
			request.NoCollide = true;
			check.Equal( 1, StackSandboxLimits.ConstraintsPerCopy( request ), "a chain weld already stops the pair colliding: no separate no-collide" );
			request.Weld = StackWeld.Original;
			check.Equal( 2, StackSandboxLimits.ConstraintsPerCopy( request ), "a weld to the original and a no-collide per copy" );

			check.True( !StackSandboxLimits.IsExplosive( Model.Cube ), "a cube isn't explosive" );
			check.True( !StackSandboxLimits.IsRagdoll( Model.Cube ), "a cube isn't a ragdoll" );
			check.True( !StackSandboxLimits.IsExplosive( null ) && !StackSandboxLimits.IsRagdoll( null ), "no model is neither" );
			var citizen = Model.Load( "models/citizen/citizen.vmdl" );
			if ( citizen is not null && !citizen.IsError )
				check.True( StackSandboxLimits.IsRagdoll( citizen ), "a many-part model counts as a ragdoll" );

			// The host is never limited, as in Sandbox.
			check.True( !StackSandboxLimits.Applies( me ), "the host isn't limited" );
			check.True( !StackSandboxLimits.Applies( null ), "no caller, nothing to limit" );
			LimitsSystem.MaxPropsPerPlayer = 0;
			check.Equal( null, StackSandboxLimits.Check( me, prop, StackFixture.Request( 5 ) ), "the host passes even a limit of 0" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 5 ), 1000f ), "and so does the host's whole check" );

			// Against a player's counts and Sandbox's current maximums.
			var data = PlayerData.For( me );
			check.True( data is not null, "the local player has player data" );
			var usedProps = StackSandboxLimits.Used( data, StackSandboxLimits.Props );
			var usedConstraints = StackSandboxLimits.Used( data, StackSandboxLimits.Constraints );

			LimitsSystem.MaxPropsPerPlayer = usedProps + 4;
			check.Equal( null, StackSandboxLimits.Fits( data, prop, StackFixture.Request( 4 ) ), "a stack that fits the prop limit" );
			var props = StackSandboxLimits.Fits( data, prop, StackFixture.Request( 5 ) );
			check.Equal( "stack.refuse.server_limit", props?.Reason, "a stack one past the prop limit" );
			check.Equal( "4", props?.Tokens?["left"], "room for four" );
			LimitsSystem.MaxPropsPerPlayer = -1;
			check.Equal( null, StackSandboxLimits.Fits( data, prop, StackFixture.Request( 500 ) ), "no prop limit" );

			LimitsSystem.MaxConstraints = usedConstraints + 5;
			var welded = StackFixture.Request( 3 );
			welded.Weld = StackWeld.Original;
			welded.NoCollide = true;
			var constraints = StackSandboxLimits.Fits( data, prop, welded );
			check.Equal( "#limit.constraints", constraints?.Tokens?["category"], "six constraints don't fit in five" );
			welded.NoCollide = false;
			check.Equal( null, StackSandboxLimits.Fits( data, prop, welded ), "three do" );

			// The host's whole check refuses a caller Sandbox limits (the host stands in for a client here).
			StackServerHost.State().SandboxLimitsApply = ( Connection caller ) => true;
			check.True( StackSandboxLimits.Applies( me ), "the override limits the host" );
			LimitsSystem.MaxPropsPerPlayer = usedProps + 2;
			var whole = StackServerHost.Check( me, prop, StackFixture.Request( 3 ), 1000f );
			check.Equal( "stack.refuse.server_limit", whole?.Reason, "the host's check refuses a stack past Sandbox's prop limit" );
			check.Equal( "2", whole?.Tokens?["left"], "naming the room left" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 2 ), 1000f ), "and allows one that fits" );
			check.True( StackServerHost.Begin( me, prop, StackFixture.Request( 3 ), null, out var refused ) is null
				&& refused?.Reason == "stack.refuse.server_limit", "a refused stack isn't queued" );
			StackServerHost.State().SandboxLimitsApply = null;

			// Counting copies straight into Sandbox (a stack whose tool went away) reaches its LimitsSystem.
			// Sandbox only counts in multiplayer, so here this proves the call binds and runs.
			check.True( prop.Scene.GetSystem<LimitsSystem>() is not null, "Sandbox's limits system is found from a script" );
			var orphan = StackFixture.Prop( StackFixture.Origin + Vector3.Up * 200, Rotation.Identity );
			StackSandboxLimits.Track( me, new List<GameObject> { orphan } );
			StackSandboxLimits.Track( me, new List<GameObject>() );
			StackFixture.Destroy( orphan );

			LimitsSystem.MaxPropsPerPlayer = 100;
			check.Equal( "0", StackSandboxLimits.Fits( null, prop, StackFixture.Request( 1 ) )?.Tokens?["left"], "a player Sandbox has no data for has no room" );
		}
		finally
		{
			LimitsSystem.MaxPropsPerPlayer = maxProps;
			LimitsSystem.MaxConstraints = maxConstraints;
			StackFixture.Destroy( prop );
			StackFixture.ResetHost();
		}

		return check.Result();
	}
}
