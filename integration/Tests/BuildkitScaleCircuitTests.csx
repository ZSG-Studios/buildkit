/// <summary>
/// Scale: 2000 Circuit add gates in 100 wired chains of 20, made and wired the host's way. Measures
/// building and wiring them, a CircuitSystem tick with nothing changing (the per-tick floor every
/// server pays for placed gates), a tick where every gate's free input changes (each gate evaluates
/// once and the change ripples down its chain, held back by the 2 ms gate lane), how many ticks the
/// held-back work takes to settle, and removing them all. The lane bound is exact: every busy and
/// settling tick stays within MaxWorkMsPerTick plus its largest item (Within, with half a
/// millisecond of clock jitter) — the wall-clock averages are recorded, not asserted
/// (integration/Docs/Scale.md). The other budgets are several times the measured numbers, so a busy
/// machine doesn't fail them.
/// </summary>
public static class BuildkitScaleCircuitTests
{
	const int Chains = 100;
	const int PerChain = 20;
	const int Ticks = 20;
	const int SettleTicks = 500;

	// Budgets, milliseconds. The lane bound itself is asserted through Within, not through these.
	const double IdleTickBudget = 3;
	const double BuildBudget = 2000;
	const double CleanBudget = 300;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var scale = new BuildkitScale( "circuit 2000 gates" );
		var rig = new BuildkitRig( 2 );
		var policy = CircuitPolicy.Current();
		var maxComponents = policy.MaxComponentsPerPlayer;
		var made = new List<GameObject>();
		try
		{
			policy.MaxComponentsPerPlayer = 0;
			var liveBefore = CircuitSystem.State().Live.Count;

			var build = BuildkitScale.Start();
			var chains = new List<List<CircuitComponent>>();
			for ( var c = 0; c < Chains; c++ )
			{
				var chain = new List<CircuitComponent>();
				for ( var i = 0; i < PerChain; i++ )
				{
					var gate = Gate( rig, new Vector3( i * 8f, c * 8f, 0f ), made );
					if ( i > 0 )
					{
						var refused = rig.Wire( chain[i - 1], "Out", gate, "A" );
						if ( refused is not null )
						{
							check.True( false, "wiring a chain: " + refused );
							return scale.Finish( check );
						}
					}

					chain.Add( gate );
				}

				chains.Add( chain );
			}

			var buildMs = BuildkitScale.Ms( build );
			scale.Add( "build_and_wire_ms", buildMs );
			check.Equal( liveBefore + Chains * PerChain, CircuitSystem.State().Live.Count, "every gate is live" );
			check.True( buildMs < BuildBudget, $"building and wiring 2000 gates took {buildMs:0} ms (budget {BuildBudget})" );

			// Settle, then idle ticks: nothing changes.
			for ( var i = 0; i < 3; i++ ) CircuitSystem.Step( 0.015f );
			var idle = new List<double>();
			for ( var i = 0; i < Ticks; i++ )
			{
				var watch = BuildkitScale.Start();
				CircuitSystem.Step( 0.015f );
				idle.Add( BuildkitScale.Ms( watch ) );
			}

			scale.Series( "idle_tick_ms", idle );
			check.True( idle.Average() < IdleTickBudget, $"an idle tick of 2000 gates averages {idle.Average():0.00} ms (budget {IdleTickBudget})" );

			// Busy ticks: every gate's B input changes, as if each were fed by a changing wire. One owner,
			// so Circuit's per-owner work and time budgets hold the rest for later ticks. The lane bound
			// is exact, so it is asserted through Within; the wall-clock average is recorded only.
			var busy = new List<double>();
			var evaluations = new List<double>();
			var held = new List<double>();
			var laneOver = 0;
			for ( var t = 0; t < Ticks; t++ )
			{
				var value = CircuitValue.Of( (double)(t + 1) );
				var watch = BuildkitScale.Start();
				// Queue inputs before Step so the gate lane times their evaluation. A separate
				// Flush after Step spends the between-step allowance and carries it into the next tick.
				foreach ( var chain in chains )
				{
					foreach ( var gate in chain )
					{
						if ( gate.Accept( "B", value ) ) CircuitSystem.MarkDirty( gate );
					}
				}

				CircuitSystem.Step( 0.015f );
				busy.Add( BuildkitScale.Ms( watch ) );
				if ( !CircuitSystem.State().Gates.Within( 0.5 ) ) laneOver++;
				evaluations.Add( CircuitSystem.State().Work );
				held.Add( Waiting() );
			}

			scale.Series( "busy_tick_ms", busy );
			scale.Add( "busy_evaluations_per_tick", evaluations.Average() );
			scale.Add( "busy_held_back_per_tick", held.Average() );
			check.Equal( 0, laneOver, $"every busy tick's gate lane stays within MaxWorkMsPerTick ({policy.MaxWorkMsPerTick}) plus its largest item + 0.5 ms" );

			// What the budgets held back runs on later ticks until nothing waits, still inside the lane.
			var settleMs = new List<double>();
			var settleOver = 0;
			while ( settleMs.Count < SettleTicks && Waiting() > 0 )
			{
				var watch = BuildkitScale.Start();
				CircuitSystem.Step( 0.015f );
				settleMs.Add( BuildkitScale.Ms( watch ) );
				if ( !CircuitSystem.State().Gates.Within( 0.5 ) ) settleOver++;
			}

			scale.Add( "settle_ticks", settleMs.Count );
			if ( settleMs.Count > 0 ) scale.Series( "settle_tick_ms", settleMs );
			check.Equal( 0, Waiting(), $"the held-back work settles within {SettleTicks} ticks ({settleMs.Count})" );
			check.Equal( 0, settleOver, "every settling tick stays inside the gate lane's Within bound too" );

			// Every chain settled: gate i outputs i+1 times the last value (A carries the sum down).
			var last = (double)Ticks;
			check.Equal( last * PerChain, BuildkitRig.Number( chains[0][PerChain - 1] ), "the first chain's end carries the whole sum" );
			check.Equal( last * PerChain, BuildkitRig.Number( chains[Chains - 1][PerChain - 1] ), "so does the last chain's" );

			var clean = BuildkitScale.Start();
			foreach ( var go in made )
			{
				if ( go.IsValid() ) go.DestroyImmediate();
			}

			CircuitSystem.Prune();
			var cleanMs = BuildkitScale.Ms( clean );
			scale.Add( "remove_ms", cleanMs );
			check.True( cleanMs < CleanBudget, $"removing 2000 gates took {cleanMs:0} ms (budget {CleanBudget})" );
			check.Equal( liveBefore, CircuitSystem.State().Live.Count, "no gate stays live" );
		}
		finally
		{
			foreach ( var go in made )
			{
				if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
			}

			rig.Clean();
			policy.MaxComponentsPerPlayer = maxComponents;
		}

		return scale.Finish( check );
	}

	// Components the loop guard or the budgets are holding for a later tick, or still queued.
	static int Waiting() => CircuitSystem.State().Deferred.Count + CircuitSystem.State().Queued.Count;

	// A bare owned object carrying an add gate: no model or physics, so the numbers are Circuit's own.
	static CircuitComponent Gate( BuildkitRig rig, Vector3 offset, List<GameObject> made )
	{
		var go = new GameObject( false, "bk_scale_gate" );
		go.WorldPosition = rig.Base + offset;
		Ownable.Set( go, rig.Caller );
		var gate = CircuitCatalog.Find( "gate.add" ).Create( go );
		gate.CatalogId = "gate.add";
		go.Enabled = true;
		made.Add( go );
		return gate;
	}
}
