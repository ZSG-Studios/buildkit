/// <summary>
/// Count-exact fairness of every scheduler under a 64-owner crowd, driven below the request layer in
/// one synchronous test (spec section 2). 64 simulated owners (the Owners seams, not Connections) run
/// 2000 bare Circuit gates keyed owner by owner, 64 one-op chips, one 4-copy Stack job each and one
/// 4-root Blueprint paste job each (through the paste driver, within MaxRunningPastes), with the two
/// job phases stepped together so a mid-phase departure hits running jobs; then 50 bare removal roots
/// per owner in Circuit's, Blueprint's and Stack's removal queues. A driven clock costs a fixed 5 µs
/// a read, so every time budget is exact. Asserts, every step:
/// - every lane stays within its limit plus its largest item (Within( 0 ));
/// - every owner gets its first service within its scheduler's own predicted bound (ceil(owners /
///   items per step) + 1; Blueprint by queue position over MaxRunningPastes and the job's steps);
/// - work per owner is fair (Jain index over 50 steps >= 0.95) for the schedulers without a run-slot
///   limit, and every owner's identical job does the same work;
/// - no owner resolves to Guid.Empty anywhere;
/// - after one owner leaves the simulated set, its stack and paste jobs stop within PruneEvery + 1
///   step and its per-owner entries are gone;
/// - the removal lanes destroy at most RemoveObjectsPerTick objects a step and drain completely:
///   queues, rings and pending sets end empty.
/// </summary>
public static class BuildkitCrowdFairnessTests
{
	const int Owners = 64;
	const int Gates = 2000;
	const int StackCopies = 4;
	const int PasteRoots = 4;
	const int RemovalRoots = 50;
	const int Steps = 50;
	const int LeaveStep = 2;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 1 );
		var scene = Game.ActiveScene;
		var state = CircuitSystem.State();
		var circuitPolicy = CircuitPolicy.Current();
		var clock = new double[] { 1000.0 };
		var stackClock = new double[] { 2000.0 };
		var blueprintClock = new double[] { 3000.0 };
		var perCopy = new double[] { 0.05 };
		var made = new List<GameObject>();
		var trackedRoots = new List<GameObject>();
		try
		{
			var owners = BuildkitRig.Simulate( Owners );
			check.Equal( Owners, owners.Count, "64 simulated owners" );
			check.True( owners.All( x => x != Guid.Empty ), "no owner resolves to Guid.Empty" );

			// The driven clocks: each read of an addon's clock moves that addon's fake time 5 µs (or
			// 0.15 ms for Blueprint), so every Mark/Charge pair (one item) costs exactly that. Chip
			// time is quota-measured and needs no override.
			CircuitClock.State().Override = () =>
			{
				clock[0] += 0.005;
				return clock[0];
			};

			// ---- Circuit gates: 2000 bare gates keyed to the owners, dirtied every step. ----
			var gates = new List<CircuitComponent>();
			for ( var i = 0; i < Gates; i++ )
			{
				var owner = owners[i % Owners];
				var go = new GameObject( false, "bk_crowd_gate" );
				go.WorldPosition = rig.Base + BuildkitRig.Grid( Vector3.Zero, 8, new Vector3( 60f, 60f, 0f ), i );
				CircuitOwners.State().Keys[go] = owner;
				made.Add( go );
				var gate = CircuitCatalog.Find( "gate.add" ).Create( go );
				gate.CatalogId = "gate.add";
				go.Enabled = true;
				gates.Add( gate );
			}

			// The attach evaluations run between steps, under MaxWorkMsBetweenSteps.
			for ( var i = 0; i < 40 && (state.Queued.Count > 0 || state.Deferred.Count > 0); i++ ) CircuitSystem.Step( 0.02f );
			check.True( owners.All( x => CircuitSystem.OwnedBy( x ) >= Gates / Owners - 1 ), "every owner counts its gates" );

			var gateFirst = new Dictionary<Guid, int>();
			var gateWork = new Dictionary<Guid, double>();
			var gateBound = 0;
			for ( var step = 1; step <= Steps; step++ )
			{
				var value = CircuitValue.Of( (double)step );
				foreach ( var gate in gates )
				{
					if ( gate.Accept( "A", value ) ) CircuitSystem.MarkDirty( gate );
				}

				CircuitSystem.Step( 0.02f );
				check.True( state.Gates.Within( 0 ), $"gates step {step} stays within its lane plus one item ({state.Gates.Spent:0.000} ms, largest {state.Gates.LargestItemMs:0.000})" );
				check.True( !state.WorkByOwner.ContainsKey( Guid.Empty ), "no gate work is charged to Guid.Empty" );
				if ( step == 1 ) gateBound = ( Owners + Math.Max( 1, state.Work ) - 1 ) / Math.Max( 1, state.Work ) + 1;
				foreach ( var owner in owners )
				{
					if ( state.WorkByOwner.TryGetValue( owner, out var work ) && work > 0 )
					{
						if ( !gateFirst.ContainsKey( owner ) ) gateFirst[owner] = step;
						gateWork[owner] = ( gateWork.TryGetValue( owner, out var sofar ) ? sofar : 0 ) + work;
					}
				}
			}

			var gateWorst = gateFirst.Values.DefaultIfEmpty( 0 ).Max();
			check.True( gateFirst.Count == Owners && gateWorst <= gateBound, $"every owner's gates were served within {gateBound} steps (worst {gateWorst})" );
			check.True( Jain( owners, gateWork ) >= 0.95, $"gate work per owner is fair over {Steps} steps (Jain {Jain( owners, gateWork ):0.000})" );

			// ---- Chips: one one-op chip per owner; the chip ring gives out the turns. ----
			var chips = new List<CircuitChipComponent>();
			var chipTurns = new List<double[]>();
			for ( var o = 0; o < Owners; o++ )
			{
				chips.Add( ChipFor( rig, owners[o], made ) );
				chipTurns.Add( new double[] { 0.0 } );
			}

			check.Equal( Owners, chips.Count( x => x.Running ), "every chip runs" );
			var chipFirst = new Dictionary<Guid, int>();
			var chipWork = new Dictionary<Guid, double>();
			for ( var step = 1; step <= Steps; step++ )
			{
				CircuitSystem.Step( 0.02f );
				check.True( CircuitChipSystem.State().Chips.Within( 0 ), $"chip step {step} keeps the chip lane within its bound" );
				for ( var o = 0; o < Owners; o++ )
				{
					var turns = ChipTurns( chips[o] );
					var delta = turns - chipTurns[o][0];
					if ( delta > 0 )
					{
						chipTurns[o][0] = turns;
						if ( !chipFirst.ContainsKey( owners[o] ) ) chipFirst[owners[o]] = step;
						chipWork[owners[o]] = ( chipWork.TryGetValue( owners[o], out var sofar ) ? sofar : 0 ) + delta;
					}
				}
			}

			var chipTurnsPerStep = Math.Max( 1, (int)Math.Ceiling( chipWork.Values.DefaultIfEmpty( 0 ).Max() / Steps ) );
			var chipBound = ( Owners + chipTurnsPerStep - 1 ) / chipTurnsPerStep + 1;
			var chipWorst = chipFirst.Values.DefaultIfEmpty( 0 ).Max();
			check.True( chipFirst.Count == Owners && chipWorst <= chipBound, $"every chip ran within {chipBound} steps (worst {chipWorst})" );
			check.True( Jain( owners, chipWork ) >= 0.95, $"chip turns per owner are fair over {Steps} steps (Jain {Jain( owners, chipWork ):0.000})" );

			// ---- Stack and Blueprint together: one 4-copy stack and one 4-root paste per owner, in
			// their queues at once, so a mid-phase departure hits running jobs. ----
			StackServerHost.Policy().Reset();
			StackClock.State().Override = () => stackClock[0];
			var stackJobs = new List<StackJob>();
			for ( var o = 0; o < Owners; o++ )
			{
				var source = rig.Prop( BuildkitRig.Grid( new Vector3( 0f, 0f, 2000f ), 8, new Vector3( 400f, 400f, 0f ), o ), "bk_crowd_stack" );
				var request = new StackRequest { Count = StackCopies, Weld = StackWeld.Chain, Freeze = true };
				var job = new StackJob( rig.Caller, source, request, StackServerHost.Placements( source, request ), new StackJobEvents
				{
					Spawned = ( GameObject copy, int left ) => { stackClock[0] += perCopy[0]; }
				} )
				{ OwnerId = owners[o] };
				StackServerHost.State().Queue.Add( job );
				StackServerHost.State().Players[owners[o]] = new StackPlayerState { Active = job };
				stackJobs.Add( job );
			}

			BlueprintPolicy.Current().Reset();
			// The Paste lane's time binds, not the read counts: the read caps off, so the run slots
			// (MaxRunningPastes) and the clock are what pace the queue, like BlueprintBudgetTests.
			BlueprintPolicy.Current().PrepareObjectsPerTick = 0;
			BlueprintPolicy.Current().ReadObjectsPerMinute = 0;
			BlueprintPolicy.Current().ServerReadObjectsPerSecond = 0;
			var props = new List<GameObject>();
			for ( var i = 0; i < PasteRoots; i++ ) props.Add( rig.Prop( new Vector3( i * 80f, -400f, 600f ), "bk_crowd_bp" ) );
			var origin = new Transform( props[0].WorldPosition );
			var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( props, origin ), origin ) );
			check.True( data is not null && data.Count == PasteRoots, "a 4-root blueprint" );
			if ( data is null ) return check.Result();

			var clusters = BlueprintClusters.Find( data.Objects );
			BlueprintClock.State().Override = () =>
			{
				blueprintClock[0] += 0.15;
				return blueprintClock[0];
			};

			var driver = BlueprintPasteDriver.For( scene );
			var pasteJobs = new List<BlueprintPasteJob>();
			for ( var o = 0; o < Owners; o++ )
			{
				var at = new Transform( rig.Base + BuildkitRig.Grid( new Vector3( 0f, 0f, 4000f ), 8, new Vector3( 400f, 400f, 0f ), o ) );
				var job = new BlueprintPasteJob( scene, null, data, at, true, true ) { OwnerId = owners[o], Clusters = clusters };
				driver.Enqueue( job );
				pasteJobs.Add( job );
			}

			var stackPolicy = StackServerHost.Policy();
			var perTurn = Math.Max( 1, stackPolicy.SpawnsPerTick );
			var perStepCap = stackPolicy.SpawnsPerTickTotal > 0 ? Math.Min( Owners * perTurn, stackPolicy.SpawnsPerTickTotal ) : Owners * perTurn;
			var stackBound = ( Owners + perStepCap / perTurn - 1 ) / ( perStepCap / perTurn ) + 1;
			var slots = Math.Max( 1, BlueprintPolicy.Current().MaxRunningPastes );
			var stackFirst = new Dictionary<Guid, int>();
			var pasteFirst = new Dictionary<Guid, int>();
			var firstWindowSteps = 0;
			for ( var step = 1; step <= Steps * 4; step++ )
			{
				var stacksLeft = StackServerHost.State().Queue.Count > 0;
				if ( stacksLeft )
				{
					StackServerHost.Tick( RealTime.Now );
					check.True( StackServerHost.State().Copies.Within( 0 ), $"stack step {step} stays within its lane plus one copy" );
				}

				var pastesLeft = pasteJobs.Any( x => !x.IsDone );
				if ( pastesLeft )
				{
					driver.NewTick();
					driver.StepPastes();
					check.True( driver.Paste.Within( 0 ), $"paste step {step} stays within its lane plus one item" );
					if ( firstWindowSteps == 0 && pasteJobs.Take( slots ).All( x => x.IsDone ) ) firstWindowSteps = step;
				}

				for ( var o = 0; o < Owners; o++ )
				{
					if ( stackJobs[o].Copies().Count > 0 && !stackFirst.ContainsKey( owners[o] ) ) stackFirst[owners[o]] = step;
					if ( pasteJobs[o].ReadObjects > 0 && !pasteFirst.ContainsKey( owners[o] ) ) pasteFirst[owners[o]] = step;
				}

				if ( step == LeaveStep ) Leave( check, owners[Owners - 1], stackJobs[Owners - 1], pasteJobs[Owners - 1], driver );
				if ( !stacksLeft && !pastesLeft ) break;
			}

			var stackWorst = stackFirst.Values.DefaultIfEmpty( 0 ).Max();
			check.True( stackFirst.Count == Owners - 1 && stackWorst <= stackBound, $"every staying stack got a turn within {stackBound} steps (worst {stackWorst})" );

			var pasteWorst = 0;
			for ( var o = 0; o < Owners - 1; o++ )
			{
				var bound = PasteBound( o + 1, slots, firstWindowSteps );
				var first = pasteFirst.TryGetValue( owners[o], out var at ) ? at : 0;
				pasteWorst = Math.Max( pasteWorst, first );
				if ( first == 0 || first > bound ) check.True( false, $"paste owner {o} read within {bound} steps (took {first})" );
			}

			check.True( pasteJobs[Owners - 1].IsCancelled && pasteJobs[Owners - 1].ReadObjects == 0, "the departed owner's paste was cancelled before it did anything" );
			check.True( stackJobs[Owners - 1].Done, "the departed owner's stack stopped" );
			check.True( stackJobs[Owners - 1].Copies().Count < StackCopies, "with copies still owed" );
			check.True( pasteJobs.Where( x => x.OwnerId != owners[Owners - 1] ).All( x => x.IsDone && !x.IsCancelled && x.Spawned == PasteRoots ), $"every staying paste brought {PasteRoots} roots" );
			check.True( stackJobs.Where( x => x.OwnerId != owners[Owners - 1] ).All( x => x.Done && x.Copies().Count == StackCopies ), $"every staying stack placed {StackCopies} copies" );
			foreach ( var job in stackJobs ) trackedRoots.AddRange( job.Copies() );
			foreach ( var job in pasteJobs ) trackedRoots.AddRange( job.Roots );

			// ---- Removal: 50 bare roots per owner into each queue, then the lanes drain them. ----
			BlueprintClock.State().Override = () =>
			{
				blueprintClock[0] += 0.005;
				return blueprintClock[0];
			};
			var circuitStart = CircuitRemoval.Queue().ObjectsDestroyed;
			var blueprintStart = BlueprintRemoval.Queue().ObjectsDestroyed;
			var stackStart = StackRemoval.Queue().ObjectsDestroyed;
			for ( var o = 0; o < Owners; o++ )
			{
				for ( var r = 0; r < RemovalRoots; r++ )
				{
					var circuitRoot = new GameObject( false, "bk_crowd_circuit_removal" );
					var blueprintRoot = new GameObject( false, "bk_crowd_blueprint_removal" );
					var stackRoot = new GameObject( false, "bk_crowd_stack_removal" );
					made.Add( circuitRoot );
					made.Add( blueprintRoot );
					made.Add( stackRoot );
					CircuitRemoval.Take( new[] { circuitRoot }, owners[o], null, 0 );
					BlueprintRemoval.Take( new[] { blueprintRoot }, owners[o], null, 0 );
					StackRemoval.Take( new[] { stackRoot }, owners[o], null, 0 );
				}
			}

			check.Equal( Owners * RemovalRoots, CircuitRemoval.Queue().PendingCount, "Circuit's queue holds every owner's roots" );
			check.Equal( Owners, CircuitRemoval.Queue().OwnerCount, "one ring entry per owner" );
			check.Equal( Owners * RemovalRoots, BlueprintRemoval.Queue().PendingCount, "Blueprint's queue holds every owner's roots" );
			check.Equal( Owners * RemovalRoots, StackRemoval.Queue().PendingCount, "Stack's queue holds every owner's roots" );

			var circuitCap = circuitPolicy.RemoveObjectsPerTick;
			var blueprintCap = BlueprintPolicy.Current().RemoveObjectsPerTick;
			var stackCap = stackPolicy.RemoveObjectsPerTick;
			var over = 0;
			var slowestCap = Math.Min( circuitCap, Math.Min( blueprintCap, stackCap ) );
			var guard = ( Owners * RemovalRoots / Math.Max( 1, slowestCap ) ) + 10;
			while ( guard-- > 0 && ( CircuitRemoval.Queue().PendingCount > 0 || BlueprintRemoval.Queue().PendingCount > 0 || StackRemoval.Queue().PendingCount > 0 ) )
			{
				var circuitBefore = CircuitRemoval.Queue().ObjectsDestroyed;
				var blueprintBefore = BlueprintRemoval.Queue().ObjectsDestroyed;
				var stackBefore = StackRemoval.Queue().ObjectsDestroyed;

				CircuitSystem.Step( 0.02f );
				check.True( state.Removal.Within( 0 ), "Circuit's removal lane stays within its budget plus one root" );

				driver.NewTick();
				driver.StepRemoval( false );
				check.True( driver.Removal.Within( 0 ), "Blueprint's removal lane stays within its budget plus one root" );

				var removal = StackServerHost.OpenRemoval( false );
				StackRemoval.Step( removal, stackCap );
				check.True( removal.Within( 0 ), "Stack's removal lane stays within its budget plus one root" );

				if ( CircuitRemoval.Queue().ObjectsDestroyed - circuitBefore > circuitCap ) over++;
				if ( BlueprintRemoval.Queue().ObjectsDestroyed - blueprintBefore > blueprintCap ) over++;
				if ( StackRemoval.Queue().ObjectsDestroyed - stackBefore > stackCap ) over++;
			}

			check.Equal( 0, over, "no removal step passed its object cap" );
			check.Equal( 0, CircuitRemoval.Queue().PendingCount, "Circuit's removal queue drained" );
			check.Equal( 0, BlueprintRemoval.Queue().PendingCount, "Blueprint's removal queue drained" );
			check.Equal( 0, StackRemoval.Queue().PendingCount, "Stack's removal queue drained" );
			check.Equal( 0, CircuitRemoval.Queue().OwnerCount, "Circuit's removal ring is empty" );
			check.Equal( 0, BlueprintRemoval.Queue().OwnerCount, "Blueprint's removal ring is empty" );
			check.Equal( 0, StackRemoval.Queue().OwnerCount, "Stack's removal ring is empty" );
			check.Equal( (long)(Owners * RemovalRoots), CircuitRemoval.Queue().ObjectsDestroyed - circuitStart, "Circuit destroyed its own roots" );
			check.Equal( (long)(Owners * RemovalRoots), BlueprintRemoval.Queue().ObjectsDestroyed - blueprintStart, "Blueprint destroyed its own roots" );
			check.Equal( (long)(Owners * RemovalRoots), StackRemoval.Queue().ObjectsDestroyed - stackStart, "Stack destroyed its own roots" );

			// The queues and per-owner entries the crowd used are all gone again.
			check.True( StackServerHost.State().Queue.Count == 0 && StackServerHost.State().JobsByOwner.Count == 0, "Stack's queue and per-owner entries are gone" );
			check.Equal( 0, state.Queued.Count + state.Deferred.Count, "Circuit holds no gate work" );
		}
		finally
		{
			CircuitClock.State().Override = null;
			BlueprintClock.State().Override = null;
			StackClock.State().Override = null;
			foreach ( var go in made )
			{
				if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
			}

			rig.Track( trackedRoots );
			rig.Clean();
			StackServerHost.Policy().Reset();
			BlueprintPolicy.Current().Reset();
		}

		return check.Result();
	}

	// Blueprint's predicted bound for the owner whose paste sits at <paramref name="position"/> in
	// line (1-based): (position / MaxRunningPastes) rounds up, times the steps one job takes, plus 1.
	static int PasteBound( int position, int slots, int jobSteps ) => ( position + slots - 1 ) / slots * Math.Max( 1, jobSteps ) + 1;

	// One owner leaves the simulated set: its stack job stops at the next prune (within PruneEvery
	// seconds, so the next tick with an advanced clock), its paste at the driver's next pass.
	static void Leave( BuildkitCheck check, Guid owner, StackJob stackJob, BlueprintPasteJob pasteJob, BlueprintPasteDriver driver )
	{
		CircuitOwners.State().Simulated.Remove( owner );
		BlueprintOwners.State().Simulated.Remove( owner );
		StackOwners.State().Simulated.Remove( owner );
		AlignOwners.State().Simulated.Remove( owner );

		StackServerHost.Tick( RealTime.Now + StackServerHost.PruneEvery + 0.1f );
		check.True( stackJob.Done, "the departed owner's stack stopped" );
		check.True( !StackServerHost.State().JobsByOwner.ContainsKey( owner ), "its stack entry is gone" );
		check.True( !StackServerHost.State().Owners.Contains( owner ), "and it left Stack's ring" );

		driver.NewTick();
		driver.StepPastes();
		check.True( pasteJob.IsCancelled, "the departed owner's paste was cancelled" );
		check.True( !driver.Owners.Contains( owner ), "and it left Blueprint's ring" );
	}

	// A bare owned object carrying a one-op chip, keyed to its owner before the component attaches.
	static CircuitChipComponent ChipFor( BuildkitRig rig, Guid owner, List<GameObject> made )
	{
		var go = new GameObject( false, "bk_crowd_chip" );
		go.WorldPosition = rig.Base;
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = Model.Cube.Bounds.Size;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		Ownable.Set( go, rig.Caller );
		CircuitOwners.State().Keys[go] = owner;
		made.Add( go );

		var bundle = new CircuitChipBundle { Source = "@name Crowd\n@persist Turns\nevent tick() {\nTurns++\n}" };
		var chip = go.AddComponent<CircuitChipComponent>();
		chip.Source = bundle.Source;
		chip.CatalogId = "chip";
		CircuitChipSystem.State().Fresh.Add( chip );
		go.Enabled = true;
		CircuitChipSystem.Program( chip, bundle, CircuitChipCompiler.Compile( bundle ) );
		return chip;
	}

	// A chip's tick-event counter, as a number (0 when it never ran).
	static double ChipTurns( CircuitChipComponent chip )
	{
		var machine = CircuitChipSystem.Machine( chip );
		var global = machine?.Code.Global( "Turns" );
		return global is not null && machine.Runtime.Globals[global.Slot] is double d ? d : 0;
	}

	// Jain index of the work per owner: 1 when everybody did the same, near 0 when one did it all.
	static double Jain( List<Guid> owners, Dictionary<Guid, double> work )
	{
		var sum = 0.0;
		var squares = 0.0;
		foreach ( var owner in owners )
		{
			work.TryGetValue( owner, out var value );
			sum += value;
			squares += value * value;
		}

		if ( squares <= 0 ) return 1.0;
		return sum * sum / ( owners.Count * squares );
	}
}
