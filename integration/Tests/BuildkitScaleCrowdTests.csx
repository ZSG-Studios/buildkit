/// <summary>
/// Scale: the crowd timeline (spec section 5). 16 simulated owners (64 with tools/Test.ps1 -Crowd64),
/// each with 30 frozen props, 40 gates in 2 welded, wired chains on 2 plates, a busy chip (a
/// calibrated loop at 90% of SoftOpsPerTick that also makes 8 holograms and moves one every tick),
/// an idle chip, a text screen and 4 lamps. Then up to 600 direct ticks in engine order (each addon's
/// meter wrapped around its tick, DetectCatchUp off): a steady phase, a build burst (a quarter of the
/// owners paste 100 props, a quarter stack 50, a quarter wire 20 gates one a tick, a quarter send one
/// Align move each), an undo storm that starts only after every build request finishes (each
/// owner's gates through Circuit's removal, the pasted roots through Blueprint's, the stack copies
/// through Stack's, plus one real RunUndo for the local player), one owner leaving, and the drain.
/// The first 20 ticks of each phase are excluded. Gates: every lane Within( 0.5 ms ) every tick
/// (exact); the totals, with one retry only for the default 16 owners, at p99 <= 16 ms, max <= 40 ms, ticks
/// over 20 ms <= 0.5%; each queue starts within 2 ticks and the timeline completes within 600
/// ticks; host collections and scene counts stay at their post-undo baseline; the crowd's networked objects stay
/// under 300 per owner, counted by kind. Network numbers are reported, never asserted. Never run
/// without -Scale (tools/Test.ps1 holds it back by name).
/// </summary>
public static class BuildkitScaleCrowdTests
{
	const int SteadyTicks = 40;
	const int TotalTicks = 600;
	const int Props = 30;
	const int GatesPerOwner = 40;
	const int ChainGates = 20;
	const int PasteProps = 100;
	const int StackCount = 50;
	const int WireBurst = 20;
	const int Holograms = 8;

	public static string Run64() => Crowd( 1, 64 );

	public static string Run()
	{
		var attempt = 0;
		return BuildkitScale.Retry( () => Crowd( ++attempt, 16 ) );
	}

	// The whole crowd run: build the world, run the timeline, assert, clean. Returns the failures.
	static string Crowd( int attempt, int owners )
	{
		var check = new BuildkitCheck();
		var scale = new BuildkitScale( "crowd" );
		scale.Add( "attempt", attempt );
		var rig = new BuildkitRig( 0 );
		var scene = Game.ActiveScene;
		var state = CircuitSystem.State();
		var initialListeners = state.Listeners.Count;
		var chipState = CircuitChipSystem.State();
		var stackState = StackServerHost.State();
		var existing = scene.GetAllObjects( false ).ToHashSet();
		var made = new List<GameObject>();
		var tracked = new List<GameObject>();
		var stackJobs = new List<StackJob>();
		var pasteJobs = new List<BlueprintPasteJob>();
		var ownerGates = new List<List<GameObject>>();
		var crowdGates = new List<CircuitComponent>();
		var busyChips = new List<CircuitChipComponent>();
		var initialTurns = new List<double>();
		var watch = BuildkitScale.Start();
		var wireLimit = CircuitPolicy.Current().MaxWiresPerPlayer;
		try
		{
			var ids = BuildkitRig.Simulate( owners );
			var chipPolicy = CircuitChipPolicy.Current();

			// Lift the per-owner caps so the build is the crowd's own doing.
			CircuitPolicy.Current().MaxComponentsPerPlayer = 0;
			CircuitPolicy.Current().MaxWiresPerPlayer = 0;
			chipPolicy.MaxChipsPerPlayer = 0;

			// The meters run by hand, in engine order, with catch-up detection off: a direct-tick
			// timeline is never a catch-up one.
			CircuitTickMeter.State().DetectCatchUp = false;
			BlueprintTickMeter.State().DetectCatchUp = false;
			StackTickMeter.State().DetectCatchUp = false;
			AlignTickMeter.State().DetectCatchUp = false;

			// ---- The build (not measured): the crowd world, owner by owner, on an 8-wide grid. ----
			var probe = rig.Chip( new CircuitChipBundle { Source = BusyProgram( 100, 0 ) }, Vector3.Zero, "bk_crowd_probe" );
			CircuitSystem.Step( 0.015f );
			CircuitSystem.Step( 0.015f );
			var probeOps = CircuitChipSystem.Runtime( probe )?.Quota.LastTickOps ?? 0;
			check.True( probeOps > 0, "the probe chip spent ops: " + probe.Error );
			if ( probeOps <= 0 ) return CleanUp( rig, made, tracked, check, scale );

			probe.GameObject.DestroyImmediate();
			CircuitSystem.Prune();
			var loopTurns = Math.Max( 1, (int)(chipPolicy.SoftOpsPerTick * 0.9 / (probeOps / 100.0)) );
			var busySource = BusyProgram( loopTurns, Holograms );
			var idleSource = "@name CrowdIdle\n@outputs Out\nOut = 1";

			var chips = 0;
			for ( var o = 0; o < owners; o++ )
			{
				var spot = BuildkitRig.Grid( Vector3.Zero, 8, new Vector3( 600f, 600f, 0f ), o );
				var gates = new List<GameObject>();
				ownerGates.Add( gates );
				for ( var p = 0; p < Props; p++ ) made.Add( rig.Prop( spot + new Vector3( p % 6 * 60f, p / 6 * 60f, 400f ), "bk_crowd_prop" ) );

				for ( var plate = 0; plate < 2; plate++ )
				{
					var holder = rig.Prop( spot + new Vector3( plate * 300f, 0f, 0f ), "bk_crowd_plate" );
					made.Add( holder );
					CircuitComponent previous = null;
					for ( var g = 0; g < ChainGates; g++ )
					{
						var gate = rig.Circuit( "gate.add", spot + new Vector3( plate * 300f + g * 50f, 60f, 0f ), "bk_crowd_gate", ids[o] );
						WeldTo( gate.GameObject, holder );
						gates.Add( gate.GameObject );
						crowdGates.Add( gate );
						if ( previous is not null )
						{
							var refused = rig.Wire( previous, "Out", gate, "A" );
							if ( refused is not null ) check.True( false, "wiring the chain: " + refused );
						}

						previous = gate;
					}
				}

				var busy = rig.Chip( new CircuitChipBundle { Source = busySource }, spot + new Vector3( 0f, 200f, 0f ), "bk_crowd_busy", ids[o] );
				busyChips.Add( busy );
				made.Add( busy.GameObject );
				made.Add( rig.Chip( new CircuitChipBundle { Source = idleSource }, spot + new Vector3( 60f, 200f, 0f ), "bk_crowd_idle", ids[o] ).GameObject );
				chips += 2;
				made.Add( rig.Circuit( "display.text_screen", spot + new Vector3( 120f, 200f, 0f ), "bk_crowd_screen", ids[o] ).GameObject );
				for ( var lamp = 0; lamp < 4; lamp++ ) made.Add( rig.Circuit( "display.lamp", spot + new Vector3( 180f + lamp * 40f, 200f, 0f ), "bk_crowd_lamp", ids[o] ).GameObject );
			}

			for ( var i = 0; i < 10; i++ ) CircuitSystem.Step( 0.015f );
			foreach ( var chip in busyChips ) initialTurns.Add( BusyTurns( chip ) );

			// One real undo entry for the local player, undone for real in the undo storm.
			var toolHolder = new GameObject( rig.Player.GameObject, true, "bk_crowd_tools" );
			made.Add( toolHolder );
			var spawnTool = toolHolder.AddComponent<CircuitGateTool>( false );
			var surface = rig.Prop( new Vector3( 0f, -800f, 400f ), "bk_crowd_surface" );
			surface.Tags.Add( "world" );
			made.Add( surface );
			var point = new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };
			var listener = toolHolder.AddComponent<BuildkitTestListener>();
			spawnTool.Spawn( point, "gate.add", null );
			var placed = listener.Created.ToList();
			rig.Track( placed );
			check.Equal( 1, placed.Count, "the local undo fixture placed exactly one gate" );
			if ( placed.Count != 1 ) return CleanUp( rig, made, tracked, check, scale );

			// The burst's 100-prop blueprint, built once, pasted by four owners.
			var pasteProps = new List<GameObject>();
			for ( var i = 0; i < PasteProps; i++ ) pasteProps.Add( rig.Prop( new Vector3( i % 10 * 70f, i / 10 * 70f, 2400f ), "bk_crowd_paste" ) );
			made.AddRange( pasteProps );
			var origin = new Transform( pasteProps[0].WorldPosition );
			var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( pasteProps, origin ), origin ) );
			check.True( data is not null && data.Count == PasteProps, "a 100-root blueprint" );
			if ( data is null ) return CleanUp( rig, made, tracked, check, scale );
			var clusters = BlueprintClusters.Find( data.Objects );

			var wiresMade = new Dictionary<Guid, int>();
			var wirerStart = 2 * owners / 4;

			scale.Add( "owners", owners );
			scale.Add( "build_ms", BuildkitScale.Ms( watch ) );
			scale.Add( "gates", owners * GatesPerOwner );
			scale.Add( "chips", chips );

			// ---- The timeline. ----
			var totals = new List<double>();
			// Charges include carried RPC work. They cannot be subtracted from wall time.
			double gatesCharge = 0;
			double chipsCharge = 0;
			double groupingCharge = 0;
			double pasteCharge = 0;
			double copyCharge = 0;
			double stackCopiesCharge = 0;
			double removedCharge = 0;
			double circuitRemovalCharge = 0;
			double stackRemovalCharge = 0;
			double blueprintRemovalCharge = 0;
			var steady = new List<double>();
			var circuitTicks = new List<double>();
			var stackTicks = new List<double>();
			var blueprintTicks = new List<double>();
			var undoTicks = new List<double>();
			var teardown = new List<double>();
			var inclusive = new List<double>();
			var allTicks = new List<double>();
			var fails = new List<string>();
			var driver = BlueprintPasteDriver.For( scene );
			var burstStart = SteadyTicks + 1;
			var burstDone = -1;
			var undoStart = -1;
			var undoDone = -1;
			var leaveTick = -1;
			var drainStart = -1;
			var drainTicks = -1;
			var warmupUntil = 20;
			var destroyedBefore = CircuitRemoval.Queue().ObjectsDestroyed + BlueprintRemoval.Queue().ObjectsDestroyed + StackRemoval.Queue().ObjectsDestroyed;
			var interval = Time.Delta * 1000f;
			Dictionary<string, double> baselineCounts = null;
			Dictionary<string, int> baselineNames = null;
			Dictionary<string, int> kinds = null;

			for ( var tick = 1; tick <= TotalTicks; tick++ )
			{
				var tickWatch = BuildkitScale.Start();
				var countMs = 0.0;
				// Phase transitions, at the top of the tick.
				if ( tick == burstStart ) warmupUntil = tick + 19;

				if ( tick == burstStart )
				{
					var submitWatch = BuildkitScale.Start();
					foreach ( var owner in ids.Take( owners / 4 ) )
					{
						var at = new Transform( rig.Base + BuildkitRig.Grid( new Vector3( 0f, 0f, 4000f ), 8, new Vector3( 500f, 500f, 0f ), ids.IndexOf( owner ) ) );
						var job = new BlueprintPasteJob( scene, null, data, at, true, true ) { OwnerId = owner, Clusters = clusters };
						driver.Enqueue( job );
						pasteJobs.Add( job );
					}

					foreach ( var owner in ids.Skip( owners / 4 ).Take( owners / 4 ) )
					{
						var source = rig.Prop( BuildkitRig.Grid( new Vector3( 0f, 0f, 6000f ), 8, new Vector3( 500f, 500f, 0f ), ids.IndexOf( owner ) ), "bk_crowd_stacksource" );
						made.Add( source );
						var request = new StackRequest { Count = StackCount, Weld = StackWeld.Chain, Freeze = true };
						var job = new StackJob( rig.Caller, source, request, StackServerHost.Placements( source, request ), null ) { OwnerId = owner };
						stackState.Queue.Add( job );
						stackJobs.Add( job );
					}

					var alignOwners = ids.Skip( 3 * owners / 4 ).ToList();
					var admitted = 0;
					var refusedBusy = 0;
					AlignServerHost.Policy().MaxRequestsPerTickTotal = 8;
					foreach ( var owner in alignOwners )
					{
						var reason = AlignServerHost.Admit( owner, 5000.0, RealTime.Now );
						if ( reason is null ) admitted++;
						else if ( reason == "align.refuse.server_busy" ) refusedBusy++;
					}

					check.Equal( Math.Min( 8, alignOwners.Count ), admitted, "Align admits up to eight owners in one step" );
					check.Equal( alignOwners.Count - admitted, refusedBusy, "excess Align requests receive server_busy" );
					AlignServerHost.Policy().MaxRequestsPerTickTotal = 0;
					AlignServerHost.Rate().Clear();
					foreach ( var owner in alignOwners )
					{
						var target = rig.Prop( BuildkitRig.Grid( new Vector3( 0f, 0f, 8000f ), 8, new Vector3( 500f, 500f, 0f ), ids.IndexOf( owner ) ), "bk_crowd_moved" );
						made.Add( target );
						var set = new AlignConstructSet();
						set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, target, target.WorldPosition, Vector3.Zero ) );
						set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, target.WorldPosition + Vector3.Up * 50f, Vector3.Zero ) );
						var destination = target.WorldPosition + Vector3.Up * 50f;
						var moved = AlignHost.Hooks().Act( rig.Caller, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = target, Constructs = set } );
						check.Equal( null, moved.Reason, "the Align burst move is allowed" );
						check.Equal( target, moved.Moved, "Align moved the requested object" );
						check.Near( destination, target.WorldPosition, 0.01f, "Align moved the target up 50 units" );
						if ( moved.UndoMarker.IsValid() ) moved.UndoMarker.DestroyImmediate();
					}

					scale.Add( "burst_submit_ms", BuildkitScale.Ms( submitWatch ) );
				}

				if ( tick > burstStart && burstDone < 0 )
				{
					var wired = 0;
					foreach ( var owner in ids.Skip( wirerStart ).Take( owners / 4 ) )
					{
						wiresMade.TryGetValue( owner, out var made2 );
						wired += made2;
					}

					if ( pasteJobs.All( x => x.IsDone ) && stackJobs.All( x => x.Done ) && wired >= owners / 4 * WireBurst )
					{
						burstDone = tick - burstStart;
						var countWatch = BuildkitScale.Start();
						kinds = CrowdKinds( scene, existing );
						kinds.TryGetValue( "holograms", out var holograms );
						check.Equal( owners * Holograms, holograms, "every busy chip contributed its networked holograms" );
						for ( var index = 0; index < busyChips.Count; index++ )
						{
							var chip = busyChips[index];
							var runtime = CircuitChipSystem.Runtime( chip );
							if ( !chip.Running || runtime is null || runtime.Holograms.Count != Holograms )
							{
								// Preserve the failed turn even when a later timing retry passes.
								var madeFlag = BusyValue( chip, "Made" );
								var offset = BusyValue( chip, "Offset" );
								Log.Info( $"[buildkit crowd chip] attempt={attempt}, index={index}, loop={loopTurns}, initial={initialTurns[index]}, N={BusyTurns( chip )}, Made={madeFlag}, Offset={offset}, runtime={runtime is not null}, error={chip.Error}" );
							}
							check.True( chip.Running && runtime is not null && runtime.OwnerId == ids[index] && BusyTurns( chip ) > initialTurns[index],
								$"busy chip {index} progressed under its owner: {chip.Error}" );
							check.True( runtime is not null && runtime.Holograms.Count == Holograms, $"busy chip {index} has eight holograms" );
						}
						countMs = BuildkitScale.Ms( countWatch );
						scale.Add( "pre_undo_count_ms", countMs );

						// The storm starts only after every build job completes: the local player's
						// real undo, then each owner's gates, pastes and stacks through their addon's
						// removal queue.
						undoStart = tick;
						warmupUntil = tick + 19;
						var previousUndos = listener.Undos;
						var undoWatch = BuildkitScale.Start();
						Player.RunUndo( rig.Caller );
						var localMs = BuildkitScale.Ms( undoWatch );
						var beforeGates = CircuitRemoval.Queue().PendingCount;
						var beforeCopies = StackRemoval.Queue().PendingCount;
						var beforePastes = BlueprintRemoval.Queue().PendingCount;
						var syntheticWatch = BuildkitScale.Start();
						var circuitWatch = BuildkitScale.Start();
						for ( var o = 0; o < owners; o++ )
						{
							CircuitRemoval.EnqueueBulk( ownerGates[o], ids[o] );
						}

						scale.Add( "circuit_handover_ms", BuildkitScale.Ms( circuitWatch ) );
						var stackWatch = BuildkitScale.Start();
						foreach ( var job in stackJobs ) StackRemoval.EnqueueBulk( job.Copies(), job.OwnerId );
						scale.Add( "stack_handover_ms", BuildkitScale.Ms( stackWatch ) );
						var blueprintWatch = BuildkitScale.Start();
						foreach ( var job in pasteJobs ) BlueprintRemoval.EnqueueBulk( job.Roots, job.OwnerId );
						scale.Add( "blueprint_handover_ms", BuildkitScale.Ms( blueprintWatch ) );
						var syntheticMs = BuildkitScale.Ms( syntheticWatch );
						scale.Add( "undo_handover_ms", BuildkitScale.Ms( undoWatch ) );
						scale.Add( "local_gate_undo_ms", localMs );
						scale.Add( "synthetic_teardown_ms", syntheticMs );
						// Pending includes batches waiting for deactivation, even before the first step.
						var gatesQueued = CircuitRemoval.Queue().PendingCount - beforeGates;
						var copiesQueued = StackRemoval.Queue().PendingCount - beforeCopies;
						var pastesQueued = BlueprintRemoval.Queue().PendingCount - beforePastes;
						scale.Add( "bulk_roots_queued", gatesQueued + copiesQueued + pastesQueued );
						check.Equal( owners * GatesPerOwner, gatesQueued, "every gate awaits removal" );
						check.Equal( owners / 4 * StackCount, copiesQueued, "every copy awaits removal" );
						check.Equal( owners / 4 * PasteProps, pastesQueued, "every paste root awaits removal" );
						check.True( ownerGates.All( roots => roots[0].Enabled && roots[roots.Count - 1].Enabled ) &&
							stackJobs.All( job => job.Copies().Count > 0 && job.Copies()[0].Enabled ) &&
							pasteJobs.All( job => job.Roots.Count > 0 && job.Roots[0].Enabled ),
							"bulk submission does not disable batches inline" );
						check.Equal( previousUndos + 1, listener.Undos, "one real undo ran" );
						check.True( listener.Undone.Count == 1 && listener.Undone[0] == placed[0] && BuildkitRig.AllGone( placed ),
							"the real undo removed exactly the locally placed gate" );
					}
				}

				if ( undoStart > 0 && undoDone < 0 && ( CircuitRemoval.Queue().PendingCount == 0 && BlueprintRemoval.Queue().PendingCount == 0 && StackRemoval.Queue().PendingCount == 0 ) )
				{
					undoDone = tick - undoStart;

					// The baseline the leave and the drain must leave alone: everything the storm
					// freed is free, every queue is empty, and nothing new is created after this.
					var baselineWatch = BuildkitScale.Start();
					baselineCounts = BuildkitScaleMemoryTests.Counts();
					baselineNames = BuildkitScaleMemoryTests.Names();
					countMs = BuildkitScale.Ms( baselineWatch );
					scale.Add( "post_undo_count_ms", countMs );
				}

				if ( undoDone > 0 && leaveTick < 0 && tick >= undoStart + undoDone + 2 )
				{
					// One owner leaves: its entries and ring places go, what it queued drains as usual.
					var gone = ids[owners - 1];
					CircuitOwners.State().Simulated.Remove( gone );
					BlueprintOwners.State().Simulated.Remove( gone );
					StackOwners.State().Simulated.Remove( gone );
					AlignOwners.State().Simulated.Remove( gone );
					StackServerHost.Tick( RealTime.Now + StackServerHost.PruneEvery + 0.1f );
					driver.NewTick();
					driver.StepPastes();
					check.True( !stackState.JobsByOwner.ContainsKey( gone ) && !stackState.Owners.Contains( gone ), "the departed owner left Stack's entries and ring" );
					check.True( !driver.Owners.Contains( gone ), "and Blueprint's ring" );
					leaveTick = tick;
					drainStart = tick;
					warmupUntil = tick + 19;
				}

				// One tick, in engine order, each addon wrapped in its own meter.
				var catchUp = CircuitTickMeter.BeginTick( interval );
				CircuitSystem.Step( 0.015f, catchUp );
				CircuitTickMeter.EndTick();

				var stackCatch = StackTickMeter.BeginTick( interval );
				StackServerHost.Tick( RealTime.Now, stackCatch );
				StackTickMeter.EndTick();

				var pasteCatch = BlueprintTickMeter.BeginTick( interval );
				driver.Tick( pasteCatch );
				BlueprintTickMeter.EndTick();

				AlignTickMeter.BeginTick( interval );
				AlignTickMeter.EndTick();

				var total = CircuitTickMeter.State().LastMs + StackTickMeter.State().LastMs + BlueprintTickMeter.State().LastMs + AlignTickMeter.State().LastMs;

				// The wiring burst: one wire a tick per wiring owner, gate to gate across their plates.
				if ( tick > burstStart && tick <= burstStart + WireBurst )
				{
					for ( var w = 0; w < owners / 4; w++ )
					{
						var gateIndex = ( wirerStart + w ) * GatesPerOwner + tick - burstStart - 1;
						var from = crowdGates[gateIndex];
						var to = crowdGates[gateIndex + ChainGates];
						var refused = rig.Wire( from, "Out", to, "B" );
						if ( refused is not null ) fails.Add( $"wiring burst: {refused}" );
						else wiresMade[ids[wirerStart + w]] = wiresMade.TryGetValue( ids[wirerStart + w], out var sofar ) ? sofar + 1 : 1;
					}
				}

				// The first 20 ticks of each phase are excluded from the statistics.
				if ( tick > warmupUntil )
				{
					totals.Add( total );
					gatesCharge += state.Gates.Spent;
					chipsCharge += chipState.Chips.Spent;
					groupingCharge += state.Grouping.Spent;
					pasteCharge += driver.Paste.Spent;
					copyCharge += driver.Copy.Spent;
					stackCopiesCharge += stackState.Copies.Spent;
					removedCharge += chipState.RemovedEvents.Spent;
					circuitRemovalCharge += state.Removal.Spent;
					stackRemovalCharge += stackState.Removal.Spent;
					blueprintRemovalCharge += driver.Removal.Spent;
					if ( tick < burstStart ) steady.Add( total );
					if ( undoStart > 0 && undoDone < 0 ) undoTicks.Add( total );
					circuitTicks.Add( CircuitTickMeter.State().LastMs );
					stackTicks.Add( StackTickMeter.State().LastMs );
					blueprintTicks.Add( BlueprintTickMeter.State().LastMs );
					LanesWithin( fails, state, chipState, stackState, driver, tick );
				}

				var elapsed = BuildkitScale.Ms( tickWatch );
				allTicks.Add( elapsed - countMs );
				// Include submission, all warm-up ticks and the tick that drains the last root.
				if ( undoStart > 0 && undoDone < 0 )
				{
					teardown.Add( elapsed - countMs );
					inclusive.Add( elapsed );
				}

				// The queues start promptly. The fairness fixture checks per-owner service under
				// the shared lane and slot limits.
				if ( tick == burstStart + 2 )
				{
					check.True( pasteJobs.Any( x => x.ReadObjects > 0 ), "the paste queue started within two ticks" );
					check.True( stackJobs.Any( x => x.Copies().Count > 0 ), "the stack queue started within two ticks" );
				}

				var left = CircuitRemoval.Queue().PendingCount + BlueprintRemoval.Queue().PendingCount + StackRemoval.Queue().PendingCount
					+ stackState.Queue.Count + pasteJobs.Count( x => !x.IsDone ) + state.Queued.Count + state.Deferred.Count;
				if ( leaveTick > 0 && left == 0 && drainTicks < 0 )
				{
					drainTicks = tick - drainStart;
				}

				if ( drainTicks >= 0 && tick > warmupUntil ) break;
			}

			scale.Add( "burst_ticks", burstDone );
			scale.Add( "undo_ticks", undoDone );
			scale.Add( "leave_tick", leaveTick );
			scale.Add( "drain_ticks", drainTicks );
			scale.Add( "measured_ticks", totals.Count );
			scale.Series( "timeline_tick_ms", allTicks );
			scale.Series( "steady_ms", steady );
			scale.Series( "undo_ms", undoTicks );
			scale.Series( "teardown_tick_ms", teardown );
			scale.Series( "teardown_with_census_ms", inclusive );
			scale.Over( "teardown_over_20ms", teardown, 20.0 );
			check.True( teardown.Count == undoDone && teardown.Count > 1, "bulk teardown spans measured steps until drained" );
			scale.Series( "circuit_ms", circuitTicks );
			scale.Series( "stack_ms", stackTicks );
			scale.Series( "blueprint_ms", blueprintTicks );
			check.True( burstDone > 0 && undoDone > 0 && drainTicks >= 0, "the build, undo and drain phases all completed" );

			// The absolute gates, over the measured totals (the Retry sits around this whole run).
			scale.Series( "tick_ms_total", totals );
			var samples = Math.Max( 1, totals.Count );
			scale.Add( "avg_gates_charge_ms", gatesCharge / samples );
			scale.Add( "avg_chips_charge_ms", chipsCharge / samples );
			scale.Add( "avg_grouping_charge_ms", groupingCharge / samples );
			scale.Add( "avg_paste_charge_ms", pasteCharge / samples );
			scale.Add( "avg_copy_charge_ms", copyCharge / samples );
			scale.Add( "avg_stackCopies_charge_ms", stackCopiesCharge / samples );
			scale.Add( "avg_removed_charge_ms", removedCharge / samples );
			scale.Add( "avg_circuitRemoval_charge_ms", circuitRemovalCharge / samples );
			scale.Add( "avg_stackRemoval_charge_ms", stackRemovalCharge / samples );
			scale.Add( "avg_blueprintRemoval_charge_ms", blueprintRemovalCharge / samples );
			scale.Add( "avg_steady_lanes_ms", ( gatesCharge + chipsCharge + groupingCharge + pasteCharge + copyCharge + stackCopiesCharge ) / samples );
			scale.Add( "avg_event_lanes_ms", ( removedCharge + circuitRemovalCharge + stackRemovalCharge + blueprintRemovalCharge ) / samples );
			var sorted = totals.OrderBy( x => x ).ToList();
			var p99 = BuildkitScale.Percentile( sorted, 0.99 );
			var worst = totals.Count > 0 ? totals.Max() : 0;
			scale.Add( "p99_total_ms", p99 );
			scale.Add( "max_total_ms", worst );
			scale.Over( "over_20ms", totals, 20.0 );
			check.True( p99 <= 16.0, $"the total p99 stays under 16 ms ({p99:0.0})" );
			check.True( worst <= 40.0, $"the worst tick stays under 40 ms ({worst:0.0})" );
			var over20 = totals.Count( x => x > 20.0 );
			check.True( totals.Count == 0 || over20 * 1000 <= totals.Count * 5, $"at most 0.5% of ticks over 20 ms ({over20} of {totals.Count})" );

			// The burst's completions and the wire refusals.
			foreach ( var job in pasteJobs )
			{
				tracked.AddRange( job.Roots );
				check.True( job.IsDone && !job.IsCancelled && job.Spawned == PasteProps, "every burst paste finished with all roots" );
			}

			foreach ( var job in stackJobs )
			{
				tracked.AddRange( job.Copies() );
				check.True( job.Done && job.Copies().Count == StackCount, "every burst stack finished with all copies" );
			}

			check.True( BuildkitRig.AllGone( tracked ), "the undo removed every burst paste and stack root" );
			check.True( ownerGates.All( x => BuildkitRig.AllGone( x ) ), "the undo removed every crowd gate" );
			check.Equal( 0, fails.Count, "no wiring burst refusal and no lane overspend: " + string.Join( "; ", fails.Take( 3 ) ) );

			// Networked objects per owner, counted by kind, and the network numbers, reported only.
			var networked = 0;
			if ( kinds is not null ) foreach ( var kind in kinds.Keys )
			{
				scale.Add( $"net_{kind}", kinds[kind] );
				networked += kinds[kind];
			}

			check.True( networked <= owners * 300, $"the crowd keeps under 300 networked objects per owner ({networked / Math.Max( 1, owners )} average)" );
			var seconds = Math.Max( 0.001, watch.Elapsed.TotalSeconds );
			var destroyed = CircuitRemoval.Queue().ObjectsDestroyed + BlueprintRemoval.Queue().ObjectsDestroyed + StackRemoval.Queue().ObjectsDestroyed - destroyedBefore;
			scale.Add( "objects_destroyed_per_second", destroyed / seconds );
			Log.Info( "[buildkit scale] crowd reports networkable objects before undo and the removal queues' destroy rate. Sync traffic and broadcast RPCs need a real client (integration/Docs/Scale.md)." );

			// Back to baseline: the memory list and the scene's object names, taken when the storm
			// finished, must still hold after the leave and the drain.
			check.True( baselineCounts is not null && baselineNames is not null, "the storm finished and a baseline was taken" );
			if ( baselineCounts is not null && baselineNames is not null )
			{
				var countsAfter = BuildkitScaleMemoryTests.Counts();
				var namesAfter = BuildkitScaleMemoryTests.Names();
				foreach ( var name in namesAfter.Keys.Union( baselineNames.Keys ) )
				{
					baselineNames.TryGetValue( name, out var was );
					namesAfter.TryGetValue( name, out var now );
					check.True( was == now, $"scene objects named \"{name}\": {was} at baseline, {now} after the drain" );
				}

				foreach ( var entry in baselineCounts )
				{
					countsAfter.TryGetValue( entry.Key, out var now );
					var expected = entry.Key == "circuit listeners" ? initialListeners : entry.Value;
					check.Equal( expected, now, $"{entry.Key} is back at baseline after the run" );
				}
			}

			return CleanUp( rig, made, tracked, check, scale );
		}
		finally
		{
			CircuitTickMeter.State().DetectCatchUp = true;
			BlueprintTickMeter.State().DetectCatchUp = true;
			StackTickMeter.State().DetectCatchUp = true;
			AlignTickMeter.State().DetectCatchUp = true;
			CircuitChipPolicy.Current().Reset();
			StackServerHost.Policy().Reset();
			BlueprintPolicy.Current().Reset();
			foreach ( var go in made )
			{
				if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
			}

			rig.Track( tracked );
			rig.Clean();
			CircuitPolicy.Current().MaxWiresPerPlayer = wireLimit;
		}
	}

	// Every lane's Within( 0.5 ) this tick; the failures are collected for the final check.
	static void LanesWithin( List<string> fails, CircuitSystemState state, CircuitChipSystemState chipState,
		StackServerState stackState, BlueprintPasteDriver driver, int tick )
	{
		if ( !state.Gates.Within( 0.5 ) ) fails.Add( $"tick {tick}: the gate lane spent {state.Gates.Spent:0.00} ms" );
		if ( !state.Grouping.Within( 0.5 ) ) fails.Add( $"tick {tick}: the grouping lane spent {state.Grouping.Spent:0.00} ms" );
		if ( !state.Removal.Within( 0.5 ) ) fails.Add( $"tick {tick}: Circuit's removal lane spent {state.Removal.Spent:0.00} ms" );
		if ( !chipState.Chips.Within( 0.5 ) ) fails.Add( $"tick {tick}: the chip lane spent {chipState.Chips.Spent:0.00} ms" );
		if ( !chipState.RemovedEvents.Within( 0.5 ) ) fails.Add( $"tick {tick}: the chip removed lane spent {chipState.RemovedEvents.Spent:0.00} ms" );
		if ( !stackState.Copies.Within( 0.5 ) ) fails.Add( $"tick {tick}: Stack's copy lane spent {stackState.Copies.Spent:0.00} ms" );
		if ( !stackState.Removal.Within( 0.5 ) ) fails.Add( $"tick {tick}: Stack's removal lane spent {stackState.Removal.Spent:0.00} ms" );
		if ( !driver.Paste.Within( 0.5 ) ) fails.Add( $"tick {tick}: Blueprint's paste lane spent {driver.Paste.Spent:0.00} ms" );
		if ( !driver.Copy.Within( 0.5 ) ) fails.Add( $"tick {tick}: Blueprint's copy lane spent {driver.Copy.Spent:0.00} ms" );
		if ( !driver.Removal.Within( 0.5 ) ) fails.Add( $"tick {tick}: Blueprint's removal lane spent {driver.Removal.Spent:0.00} ms" );
	}

	// Count the whole crowd at the end of the build, before the undo removes objects.
	static Dictionary<string, int> CrowdKinds( Scene scene, HashSet<GameObject> existing )
	{
		var kinds = new Dictionary<string, int>();
		foreach ( var go in scene.GetAllObjects( false ) )
		{
			if ( !go.IsValid() || go.IsDestroyed || existing.Contains( go ) ) continue;
			if ( (go.Flags & GameObjectFlags.NotNetworked) != 0 || go.NetworkMode == NetworkMode.Never ) continue;

			var kind = "other";
			var name = go.Name ?? "";
			// Match only the host's "[17 ASCII digits] " prefix on Buildkit fixture names.
			if ( name.Length >= 23 && name[0] == '[' && name[18] == ']' && name[19] == ' ' &&
				name[20] == 'b' && name[21] == 'k' && name[22] == '_' )
			{
				var digit = 1;
				while ( digit < 18 && name[digit] >= '0' && name[digit] <= '9' ) digit++;
				if ( digit == 18 ) name = name.Substring( 20 );
			}
			if ( name.StartsWith( "bk_crowd_prop" ) || name.StartsWith( "bk_crowd_plate" ) || name.StartsWith( "bk_crowd_stacksource" ) || name.StartsWith( "bk_crowd_moved" ) ) kind = "props";
			else if ( name.StartsWith( "bk_crowd_gate" ) ) kind = "gates";
			else if ( name.StartsWith( "bk_crowd_busy" ) || name.StartsWith( "bk_crowd_idle" ) || name.StartsWith( "bk_crowd_screen" ) || name.StartsWith( "bk_crowd_lamp" ) ) kind = "chips_and_displays";
			else if ( name == "circuit_chip_hologram" ) kind = "holograms";
			else if ( name == CircuitGrouping.ObjectName ) kind = "group_pairs";

			kinds[kind] = kinds.TryGetValue( kind, out var count ) ? count + 1 : 1;
		}

		return kinds;
	}

	static double BusyTurns( CircuitChipComponent chip ) => BusyValue( chip, "N" );

	static double BusyValue( CircuitChipComponent chip, string name )
	{
		var machine = CircuitChipSystem.Machine( chip );
		var counter = machine?.Code.Global( name );
		return counter is not null && machine.Runtime.Globals[counter.Slot] is double value ? value : 0;
	}

	// A busy chip's source: a loop of <paramref name="turns"/> iterations a tick, making
	// <paramref name="holos"/> holograms once and moving the first one every tick after.
	static string BusyProgram( int turns, int holos )
	{
		var source = "@name CrowdBusy\n@persist N Made Offset\nevent tick() {\n";
		if ( holos > 0 )
		{
			source += "if (Made == 0) {\n";
			for ( var h = 1; h <= holos; h++ ) source += $"holoCreate({h})\n";
			source += "Made = 1\n}\n";
		}

		source += $"for (I = 1, {turns}) {{ N++ }}\n";
		if ( holos > 0 ) source += "Offset = 10 - Offset\nholoPos(1, entity():pos() + vec(0, 0, 10 + Offset))\n";
		source += "}";
		return source;
	}

	// A tagged holder with one joint under the gate, aimed at the plate (the stock weld shape).
	static void WeldTo( GameObject gate, GameObject plate )
	{
		var holder = new GameObject( gate, false, "weld" );
		holder.Tags.Add( "constraint" );
		var joint = holder.AddComponent<FixedJoint>();
		joint.Body = plate;
		holder.Enabled = true;
	}

	// Cleans up and returns the result string (with the numbers when BuildkitScale.Show is on).
	static string CleanUp( BuildkitRig rig, List<GameObject> made, List<GameObject> tracked, BuildkitCheck check, BuildkitScale scale )
	{
		foreach ( var go in made )
		{
			if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
		}

		rig.Track( tracked );
		rig.Clean();
		CircuitOwners.Clear();
		BlueprintOwners.Clear();
		StackOwners.Clear();
		AlignOwners.Clear();
		CircuitRemoval.Flush();
		BlueprintRemoval.Flush();
		StackRemoval.Flush();
		return scale.Finish( check );
	}
}
