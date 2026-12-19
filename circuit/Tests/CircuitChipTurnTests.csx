/// <summary>
/// Chip turns go round by owner (CircuitChipSystemState.Ring): each step starts with the owner
/// after the last one served, and within an owner the chips that waited longest go first. So with
/// T turns a step, no busy chip waits more than ceil(chips / T) + 1 steps between turns: three
/// simulated owners with 20 chips each, and one owner with 200.
/// </summary>
public static class CircuitChipTurnTests
{
	const string Busy = "@persist N\nevent tick() { N++ }";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			policy.Reset();
			CircuitLimits.Reset();
			Stage( check, "Owners", () => Owners( check, rig ) );
			Stage( check, "OneOwner", () => OneOwner( check, rig ) );
		}
		finally
		{
			policy.Reset();
			CircuitLimits.Reset();
			CircuitOwners.Clear();
			rig.Dispose();
		}

		return check.Result();
	}

	static void Stage( CircuitCheck check, string name, System.Action run )
	{
		try
		{
			run();
		}
		catch ( Exception exception )
		{
			check.True( false, $"{name} threw: {exception.Message}" );
		}
		finally
		{
			CircuitChipPolicy.Current().Reset();
			CircuitSystem.Prune();
		}
	}

	// Three owners, 20 busy chips each, one turn per owner per step (the owner's time is spent after
	// one run, the server's is unlimited): 3 turns a step, so each chip waits at most 21 steps.
	static void Owners( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		var chips = new List<CircuitChipComponent>();
		var owners = new List<Guid> { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
		for ( var o = 0; o < owners.Count; o++ )
		{
			for ( var i = 0; i < 20; i++ ) chips.Add( rig.ChipFor( owners[o], Busy, new Vector3( i * 20, o * 40, 3600 ) ) );
		}

		check.True( chips.All( x => CircuitChipSystem.Machine( x ) is not null ), "the 60 chips run" );
		check.True( owners.All( x => CircuitSystem.RunningBy( x ) == 20 ), "each counted under its own owner" );

		policy.SoftTimePerTickMs = 50;
		policy.TimeBurstMs = 1000000;
		policy.OwnerTimePerTickMs = 0.0001f;
		policy.ServerTimePerTickMs = 0;
		var measure = Measure( check, chips, 80 );
		check.Equal( 3, measure.MinTurns, "three turns a step, one per owner" );
		var bound = (int)Math.Ceiling( 60.0 / 3 ) + 1;
		check.True( measure.MaxWait <= bound, $"no chip waits more than ceil(60 / 3) + 1 = {bound} steps ({measure.MaxWait})" );
		check.True( state.Ring.Count == 3, "the three owners stay in the ring while their chips are busy" );
		check.Equal( 0, state.TurnOwners.Count, "the pass keeps no owner list" );

		// One turn a step server-wide: the ring hands it to each owner in turn.
		policy.ServerTimePerTickMs = 0.0001f;
		policy.OwnerTimePerTickMs = 0;
		var served = new List<Guid>();
		for ( var step = 0; step < 6; step++ )
		{
			var before = chips.Select( x => CircuitChipSystem.Machine( x ).LastTurnTick ).ToList();
			CircuitSystem.Step( 0.02f );
			var ran = chips.Where( ( x, i ) => CircuitChipSystem.Machine( x ).LastTurnTick != before[i] ).ToList();
			check.Equal( 1, ran.Count, $"step {step} gives one turn" );
			if ( ran.Count == 1 ) served.Add( CircuitSystem.OwnerOf( ran[0] ) );
		}

		check.True( served.Count == 6 && served.Take( 3 ).Distinct().Count() == 3 && served.Skip( 3 ).SequenceEqual( served.Take( 3 ) ),
			"owners take the one turn in a fixed rotation, each step after the last one served" );

		foreach ( var chip in chips ) chip.GameObject.DestroyImmediate();
		CircuitSystem.Prune();
		CircuitSystem.Step( 0.02f );
		check.Equal( 0, state.Ring.Count, "owners with no busy chips leave the ring" );
	}

	// One owner with 200 busy chips and one turn a step: least recently run first, so each chip
	// runs every 200 steps and none waits more than ceil(200 / 1) + 1.
	static void OneOwner( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var owner = Guid.NewGuid();
		policy.MaxChipsPerPlayer = 0;
		var chips = new List<CircuitChipComponent>();
		for ( var i = 0; i < 200; i++ ) chips.Add( rig.ChipFor( owner, Busy, new Vector3( (i % 20) * 20, (i / 20) * 20, 3800 ) ) );
		check.True( chips.All( x => CircuitChipSystem.Machine( x ) is not null ), "the 200 chips run" );

		policy.SoftTimePerTickMs = 50;
		policy.TimeBurstMs = 1000000;
		policy.OwnerTimePerTickMs = 0.0001f;
		policy.ServerTimePerTickMs = 0;
		var measure = Measure( check, chips, 230 );
		check.Equal( 1, measure.MinTurns, "one turn a step" );
		check.True( measure.MaxWait <= 201, $"no chip waits more than ceil(200 / 1) + 1 = 201 steps ({measure.MaxWait})" );
		check.True( chips.All( x => CircuitChipTestRig.Number( x, "N" ) >= 1 ), "every chip ran" );

		foreach ( var chip in chips ) chip.GameObject.DestroyImmediate();
		CircuitSystem.Prune();
	}

	// Runs steps and returns the fewest turns any step gave and the longest any chip went without
	// a turn (counting from the first measured step, and the wait still open at the end).
	static CircuitChipTurnMeasure Measure( CircuitCheck check, List<CircuitChipComponent> chips, int steps )
	{
		var state = CircuitChipSystem.State();
		var circuit = CircuitSystem.State();
		CircuitSystem.Step( 0.02f );
		var start = circuit.Tick;
		var last = chips.ToDictionary( x => x, x => start );
		var result = new CircuitChipTurnMeasure { MinTurns = int.MaxValue };
		for ( var i = 0; i < steps; i++ )
		{
			var ran = state.TurnsRun;
			CircuitSystem.Step( 0.02f );
			result.MinTurns = Math.Min( result.MinTurns, (int)(state.TurnsRun - ran) );
			foreach ( var chip in chips )
			{
				var machine = CircuitChipSystem.Machine( chip );
				if ( machine is null || machine.LastTurnTick != circuit.Tick ) continue;

				result.MaxWait = Math.Max( result.MaxWait, (int)(circuit.Tick - last[chip]) );
				last[chip] = circuit.Tick;
			}
		}

		foreach ( var chip in chips ) result.MaxWait = Math.Max( result.MaxWait, (int)(circuit.Tick - last[chip]) );
		check.True( chips.All( x => CircuitChipSystem.Machine( x ) is not null ), "no chip halted while waiting" );
		return result;
	}
}

/// <summary>
/// What <see cref="CircuitChipTurnTests"/> measured: the fewest turns a step gave and the longest
/// wait between a chip's turns, in steps.
/// </summary>
public sealed class CircuitChipTurnMeasure
{
	public int MinTurns { get; set; }

	public int MaxWait { get; set; }
}
