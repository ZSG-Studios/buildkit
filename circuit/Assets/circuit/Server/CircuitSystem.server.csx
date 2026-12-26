//
// Host only. Delivers values along Circuit wires.
//

/// <summary>
/// Runs Circuit on the host. When an output changes, the new value goes down each of its wires;
/// an input that really changed queues its component to evaluate. The queue is worked through
/// at once, one component per owner in turn, so a chain of gates settles in the same tick and a
/// busy owner can't starve the others, within the gate lane: <see cref="CircuitPolicySettings.MaxWorkMsPerTick"/>
/// of host time per step for the evaluations and the sweeps together (time spent between steps is
/// carried into the next one); what doesn't fit stays queued and the next step carries on with the
/// owner whose turn was next. Each component evaluates at most
/// <see cref="CircuitPolicySettings.MaxEvaluationsPerTick"/> times per tick and each owner at most
/// <see cref="CircuitPolicySettings.MaxWorkPerOwnerPerTick"/> times: a feedback loop carries on next
/// tick instead of hanging the server. Once per tick (driven by one <see cref="CircuitTickRunner"/>),
/// thinking components run from a rotating start, a slice of components is swept for dead wires,
/// Number/Bool outputs are re-sent to stock Sandbox inputs that are wired, and watched readouts
/// are sent to their watchers, and the removal lane (CircuitRemoval) destroys a few queued roots.
/// Per-owner counts are kept as components attach and detach, by the owner id CircuitOwners gives
/// (the Ownable owner, or a test's simulated owner), so no check walks the scene.
/// </summary>
public static class CircuitSystem
{
	static readonly CircuitSystemState state = new();

	/// <summary>
	/// How many ticks a component that attached without an owner has its owner read again before a
	/// count is used (tools and pastes set the owner just after enabling).
	/// </summary>
	public const int RecentTicks = 100;

	/// <summary>
	/// How many components that went away are checked per tick for having been destroyed.
	/// </summary>
	public const int DepartedChecksPerTick = 256;

	/// <summary>
	/// How many components that attached without an owner have their owner read again per tick, so a
	/// paste's owner (set just after enabling) is counted, and capped, within a few ticks.
	/// </summary>
	public const int RecentChecksPerTick = 256;

	/// <summary>
	/// How many inert components (held past a component cap) are looked at per tick for room.
	/// </summary>
	public const int InertChecksPerTick = 64;

	/// <summary>
	/// The system's bookkeeping, for tests and diagnostics.
	/// </summary>
	public static CircuitSystemState State() => state;

	/// <summary>
	/// A component came alive: record it, listen to its sources, take their current values and evaluate it.
	/// One whose owner already has MaxComponentsPerPlayer live components (or past MaxComponentsTotal
	/// on the server), from a paste, a dupe or a save, is kept inert instead (see <see cref="IsInert"/>).
	/// </summary>
	public static void Attach( CircuitComponent component )
	{
		if ( !component.IsValid() ) return;
		if ( !CircuitCatalog.Allowed( component ) )
		{
			component.Enabled = false;
			return;
		}
		if ( !CircuitWireFormat.Accepts( component ) )
		{
			Log.Warning( "Circuit: unsupported wire format. This device was disabled without converting or pruning its wires." );
			component.Enabled = false;
			return;
		}

		EnsureRunner( component );
		var attaching = !state.Entries.ContainsKey( component );
		if ( attaching )
		{
			var owner = OwnerKey( component );
			if ( OverCap( owner ) )
			{
				Hold( component );
				return;
			}

			state.Inert.Remove( component );
			var entry = new CircuitComponentEntry { Owner = owner, AttachedAt = state.Tick, Chip = component is CircuitChipComponent, OpenOutputs = CircuitOutputKinds.Open( component ) };
			state.Entries[component] = entry;
			state.Live.Add( component );
			state.Order.Add( component );
			if ( component.Thinks ) state.Thinkers.Add( component );
			if ( component.EmitsNative && component.NativeLinked() ) state.Emitters.Add( component );
			Count( state.OwnedCount, entry.Owner, 1 );
			if ( entry.Chip ) Track( state.ChipsByOwner, entry.Owner, component, true );
			if ( entry.Owner == Guid.Empty ) state.Recent.Add( component );
		}

		HashSet<string> combined = null;
		foreach ( var wire in component.Wires )
		{
			if ( wire is null || !wire.IsLive || wire.Source is not CircuitComponent source ) continue;

			Listen( source, component );
			if ( wire.Combine != CircuitCombine.Single )
			{
				combined ??= new HashSet<string>( StringComparer.OrdinalIgnoreCase );
				combined.Add( wire.Input );
				continue;
			}
			var value = source.Output( wire.Output );
			if ( value is not null ) Deliver( component, wire.Input, source, value );
		}

		if ( combined is not null )
			foreach ( var id in combined ) RefreshInput( component, id );
		Recount( component );
		if ( attaching && KeepsLevels( component ) )
		{
			foreach ( var wire in component.Wires )
			{
				if ( wire?.IsLive != true ) continue;
				var input = component.Ports.FindInput( wire.Input );
				if ( input is null ) continue;
				SampleRestored( component, input.Id );
				if ( !PendingSource( wire, 1 ) ) continue;
				var entry = state.Entries[component];
				entry.Sample ??= new CircuitMemorySample { Combined = new List<CircuitWire>() };
				entry.Sample.Combined.Add( wire );
			}
		}
		else if ( component is CircuitLatchGate latch ) BeginSample( latch, latch.TakeInitialInputs(), "Store", "Data" );
		else if ( component is CircuitToggleGate toggle ) BeginSample( toggle, toggle.TakeInitialInputs(), "In", null );
		else if ( component is CircuitCounterGate counter ) BeginSample( counter, counter.TakeInitialInputs(), "Increment", "Decrement" );
		MarkDirty( component );
		Flush();
	}

	/// <summary>
	/// A component went away: it no longer evaluates and leaves its wireless channel. Its inputs keep
	/// their values in case it comes back. Costs O(its own wires), not O(every wired source).
	/// </summary>
	public static void Detach( CircuitComponent component )
	{
		if ( component is null ) return;
		CircuitPinFeeds.Touch( component );

		if ( state.Entries.TryGetValue( component, out var entry ) )
		{
			if ( entry.Sample is not null ) CancelSample( component, entry );
			state.Entries.Remove( component );
			Count( state.OwnedCount, entry.Owner, -1 );
			Count( state.WiresByOwner, entry.Owner, -entry.Wires );
			if ( entry.Chip ) Track( state.ChipsByOwner, entry.Owner, component, false );
			if ( entry.Running ) Track( state.RunningByOwner, entry.Owner, component, false );
		}

		state.Inert.Remove( component );
		state.Live.Remove( component );
		state.Order.Remove( component );
		state.Thinkers.Remove( component );
		state.Emitters.Remove( component );
		CircuitFollow.Forget( component );
		state.Readouts.Remove( component );

		if ( state.Sources.TryGetValue( component, out var sources ) )
		{
			foreach ( var source in sources )
			{
				if ( state.Listeners.TryGetValue( source, out var listeners ) ) listeners.Remove( component );
			}

			state.Sources.Remove( component );
		}

		if ( state.Listeners.TryGetValue( component, out var targets ) )
		{
			// A returning source must not complete an interrupted initial edge.
			foreach ( var target in targets )
			{
				if ( !state.Entries.TryGetValue( target, out var other ) || other.Sample is null || !target.IsValid() ) continue;
				if ( KeepsLevels( target ) )
				{
					FinishDoorSources( target, other, component );
					continue;
				}
				var sample = other.Sample;
				if ( sample.First?.Source == component || sample.Second?.Source == component || sample.Reset?.Source == component ||
					(sample.Combined is not null && sample.Combined.Any( w => w.Source == component )) )
					CancelSample( target, other );
			}

			if ( Gone( component ) ) DropListeners( component );
			else state.Departed.Enqueue( component );
		}

		CircuitBus.Leave( component );
	}

	/// <summary>
	/// Delivers an output's new value down every wire from it.
	/// </summary>
	public static void OutputChanged( CircuitComponent source, CircuitPort port )
	{
		if ( source is null || port is null ) return;

		if ( port.Any && state.Entries.TryGetValue( source, out var record ) )
		{
			// A gate set to another kind can gain an open output after it attached.
			record.OpenOutputs = true;
			CircuitKindSync.Changed( source, record );
		}
		Touched( source );
		if ( !state.Listeners.TryGetValue( source, out var listeners ) ) return;

		// No copy: delivering only stores values and queues targets, it never changes who listens.
		foreach ( var target in listeners )
		{
			if ( !target.IsValid() ) continue;

			foreach ( var wire in target.Wires )
			{
				if ( wire is null || wire.Source != source || !wire.IsLive ) continue;
				if ( !string.Equals( wire.Output, port.Id, StringComparison.OrdinalIgnoreCase ) ) continue;

				var changed = wire.Combine == CircuitCombine.Single
					? Deliver( target, wire.Input, source, port.Value )
					: Fold( target, wire.Input, wire.Combine );
				if ( !changed ) continue;
				if ( KeepsLevels( target ) && state.Entries.TryGetValue( target, out var entry ) &&
					entry.Sample?.Combined?.Contains( wire ) == true )
					SampleRestored( target, target.Ports.FindInput( wire.Input ).Id );
				MarkDirty( target );
			}
		}

		Flush();
	}

	/// <summary>Puts one source's value into an input. An object's place is followed from now on.
	/// Returns whether the input changed.</summary>
	public static bool Deliver( CircuitComponent target, string input, CircuitComponent source, CircuitValue value )
	{
		var port = target.Ports.FindInput( input );
		if ( port is null || value is null ) return false;
		var changed = target.Accept( input, value, source );
		if ( !port.Any && CircuitSight.Moves( value, port.Type ) ) CircuitFollow.Track( target );
		return changed;
	}

	static bool Fold( CircuitComponent target, string input, int mode )
	{
		var changed = CircuitAggregate.Apply( target, input, mode );
		if ( CircuitAggregate.Moves( target, input, mode ) ) CircuitFollow.Track( target );
		return changed;
	}

	// Live values may use what is left of the gate lane, or half of it while gates wait to evaluate, so neither
	// holds up the other.
	static void FollowMoving( float delta )
	{
		var limit = state.Gates.LimitMs;
		var share = limit <= 0 ? 0 : Math.Max( 0.01, limit - (state.Gates.Spent - state.Carried) );
		if ( limit > 0 && (state.Queued.Count > 0 || state.Deferred.Count > 0) ) share = Math.Min( share, limit / 2 );
		CircuitFollow.Step( delta, state.Gates, share );
	}

	/// <summary>
	/// An input changed from outside Circuit (a stock Sandbox wire): evaluate the component now.
	/// </summary>
	public static void InputChanged( CircuitComponent component )
	{
		MarkDirty( component );
		Flush();
	}

	/// <summary>
	/// Starts delivering <paramref name="source"/>'s outputs to <paramref name="target"/>.
	/// </summary>
	public static void Listen( CircuitComponent source, CircuitComponent target )
	{
		if ( source is null || target is null ) return;

		if ( !state.Listeners.TryGetValue( source, out var listeners ) )
		{
			state.Listeners[source] = listeners = new HashSet<CircuitComponent>();
			// A source that isn't live yet may be destroyed without ever being enabled, and then never detaches.
			if ( !state.Entries.ContainsKey( source ) ) state.Departed.Enqueue( source );
		}
		listeners.Add( target );

		if ( !state.Sources.TryGetValue( target, out var sources ) )
			state.Sources[target] = sources = new HashSet<CircuitComponent>();
		sources.Add( source );
	}

	/// <summary>
	/// Queues a live component to evaluate, in its owner's queue.
	/// </summary>
	public static void MarkDirty( CircuitComponent component )
	{
		if ( component is null || !state.Entries.TryGetValue( component, out var entry ) ) return;

		Touched( component );
		if ( !state.Queued.Add( component ) ) return;

		// Chips have their own time lanes, so they queue apart from the gate lane.
		if ( component is CircuitChipComponent )
		{
			state.ChipsDirty.Enqueue( component );
			return;
		}

		if ( !state.Queues.TryGetValue( entry.Owner, out var queue ) )
			state.Queues[entry.Owner] = queue = state.SpareQueues.Count > 0 ? state.SpareQueues.Pop() : new Queue<CircuitComponent>();
		queue.Enqueue( component );
		if ( state.ReadySet.Add( entry.Owner ) ) state.Ready.Enqueue( entry.Owner );
	}

	/// <summary>
	/// Evaluates queued components, one per owner in turn, until the queues are empty or the budgets
	/// stop it. When the gate lane (MaxWorkMsPerTick) or the server's count (MaxWorkPerTick) is spent,
	/// the rest stay queued and the next flush carries on with the owner whose turn was next; a
	/// component past the loop guard, or an owner past their own caps, waits for next tick. Inside a
	/// step the time is charged to the gate lane's window; between steps (a wire made, a paste, a stock
	/// Sandbox input) evaluations stop at MaxWorkMsBetweenSteps and their time is carried into the next
	/// window, at most one full limit. Does nothing when called from inside an evaluation.
	/// </summary>
	public static void Flush()
	{
		if ( state.Flushing ) return;

		CircuitPinFeeds.Mark();
		var policy = CircuitPolicy.Current();
		var perOwner = policy.MaxWorkPerOwnerPerTick;
		var perTick = policy.MaxWorkPerTick;
		var msPerOwner = policy.MaxWorkMsPerOwnerPerTick;
		var gates = state.Gates;
		state.Flushing = true;
		try
		{
			while ( state.Ready.Count > 0 || state.ChipsDirty.Count > 0 )
			{
				// The server's count: stop here, so the next flush resumes with this owner.
				if ( state.Work >= perTick ) break;

				CircuitComponent component;
				Guid owner;
				if ( state.ChipsDirty.Count > 0 )
				{
					// Chips first: their lanes (CircuitChipSystem.HasTime) decide whether they run now.
					component = state.ChipsDirty.Dequeue();
					owner = component is not null && state.Entries.TryGetValue( component, out var chipEntry ) ? chipEntry.Owner : Guid.Empty;
				}
				else
				{
					// The gate lane: stop here, so the next flush resumes with this owner.
					if ( !GatesHave( policy ) ) break;

					owner = state.Ready.Dequeue();
					if ( !state.Queues.TryGetValue( owner, out var queue ) || queue.Count == 0 )
					{
						state.ReadySet.Remove( owner );
						DropQueue( owner );
						continue;
					}

					component = queue.Dequeue();
					if ( queue.Count > 0 ) state.Ready.Enqueue( owner );
					else
					{
						state.ReadySet.Remove( owner );
						DropQueue( owner );
					}
				}

				state.Queued.Remove( component );
				if ( !component.IsValid() || !state.Entries.TryGetValue( component, out var liveEntry ) ) continue;

				state.Evaluations.TryGetValue( component, out var count );
				state.WorkByOwner.TryGetValue( owner, out var spent );
				state.WorkMsByOwner.TryGetValue( owner, out var spentMs );
				if ( count >= policy.MaxEvaluationsPerTick || (perOwner > 0 && spent >= perOwner) || (state.Stepping && msPerOwner > 0 && spentMs >= msPerOwner) )
				{
					if ( state.DeferredSet.Add( component ) ) state.Deferred.Add( component );
					continue;
				}

				state.Evaluations[component] = count + 1;
				state.WorkByOwner[owner] = spent + 1;
				state.Work++;
				// Chips are timed by their own budgets (CircuitChipPolicy); this is the gates' time.
				var chip = component is CircuitChipComponent;
				var mark = chip ? 0 : CircuitClock.Now();
				Evaluate( component, liveEntry );
				if ( chip ) continue;

				double took;
				if ( state.Stepping )
				{
					var before = gates.Spent;
					gates.Charge( mark );
					took = gates.Spent - before;
				}
				else
				{
					took = Math.Max( 0.0, CircuitClock.Now() - mark );
					state.OutsideMs += took;
					gates.ChargeOutside( took );
				}

				state.WorkMsByOwner[owner] = spentMs + took;
			}
		}
		finally
		{
			state.Flushing = false;
		}
	}

	// Whether the gate lane has time for another evaluation: the open window inside a step, or the
	// time spent since the step began outside it (MaxWorkMsBetweenSteps).
	static bool GatesHave( CircuitPolicySettings policy )
	{
		// The step's first evaluation always runs. The stamped budget admits a window's first item,
		// but the tidy-up sweeps run before the queue and count as items too, so on a very small
		// lane they would otherwise leave no evaluation for the step at all. (This is a lane-order
		// guarantee, not the carry-over stall the template fixed.)
		if ( state.Stepping ) return state.Work == 0 || state.Gates.Has();

		var limit = policy.MaxWorkMsBetweenSteps;
		return limit <= 0 || state.OutsideMs < limit;
	}

	// Whether a sweep may go on: the gate lane has time left this step (time carried in from between
	// steps doesn't count, so it slows evaluations but never stops the clean-up), checked once per
	// SweepBatch items.
	static bool SweepHas( int done ) => done % SweepBatch != 0 || StepRoom();

	// Whether the gate lane has time left this step, not counting time carried in.
	static bool StepRoom()
	{
		var gates = state.Gates;
		return !gates.Skipped && (gates.LimitMs <= 0 || gates.Spent - state.Carried < gates.LimitMs);
	}

	/// <summary>
	/// How many items a sweep (departed, inert, recent) does between checks of the gate lane.
	/// </summary>
	public const int SweepBatch = 16;

	/// <summary>
	/// The same for the sweep of live components, whose checks cost more.
	/// </summary>
	public const int PruneBatch = 8;

	/// <summary>
	/// Runs one tick of <paramref name="delta"/> seconds: resets the loop guard and budgets, sweeps
	/// a slice of components for dead wires, evaluates what was held back, runs thinking components
	/// (from a rotating start) and the chip pass, re-sends wired native outputs and sends watched
	/// readouts. The runner calls this once per fixed update; tests call it directly.
	/// </summary>
	public static void Step( float delta ) => Step( delta, false );

	/// <summary>
	/// <see cref="Step(float)"/>, told whether this is a catch-up step (the engine running a second
	/// step in the same frame): the removal lane does nothing then. The gate lane (MaxWorkMsPerTick)
	/// opens every step, catch-up or not, since timers depend on the simulation going on; the sweeps
	/// and evaluations share it, so a step spends at most that plus one item on them.
	/// </summary>
	public static void Step( float delta, bool catchUp ) => StepMeasured( delta, catchUp, null );

	// Only a real fixed update owns a live pressure sample. Direct steps still honor catch-up.
	static void StepMeasured( float delta, bool catchUp, CircuitFixedPressure pressure )
	{
		var policy = CircuitPolicy.Current();
		state.Tick++;
		state.Work = 0;
		state.OutsideMs = 0;
		state.GroupChecks = 0;
		state.GroupPairs = 0;
		state.Evaluations.Clear();
		state.WorkByOwner.Clear();
		state.WorkMsByOwner.Clear();
		state.Physics.Clear();
		state.Gates.Begin( policy.MaxWorkMsPerTick, false );
		state.Carried = state.Gates.Spent;
		state.Removal.Begin( policy.RemovalMsPerTick, catchUp );
		state.Grouping.Begin( policy.GroupMsPerTick, false );

		state.Stepping = true;
		try
		{
			RefreshRecent( RecentChecksPerTick );
			CircuitGrouping.StepDrain();
			CheckDeparted();
			ClearOrphans();
			Sweep();
			RetryInert();
			CircuitBus.Step();
			Requeue();
			FollowMoving( delta );
			Flush();

			Think( delta );
			state.Chips?.AfterThink( delta );
			Flush();

			EmitNative();
			CircuitKindSync.Step( delta );

			var every = Math.Max( 1, policy.ReadoutEveryTicks );
			if ( state.Tick % every == 0 ) SendReadouts();

			// Signals and controls above remain live even when they spent the available headroom.
			if ( pressure?.Busy() == true )
				catchUp = true;
			if ( !catchUp ) CircuitRemoval.Step( state.Removal, policy.RemoveObjectsPerTick );

			// Use the remaining removal window. Refresh membership on every continuation
			// so a returning player keeps their remaining undo history.
			if ( state.Tick % 32 == 0 ) state.UndoTokens.SchedulePrune();
			if ( !catchUp && state.UndoTokens.PrunePending && pressure?.Busy() != true )
			{
				CircuitOwners.AddConnectedIds( state.ConnectedScratch );
				try { state.UndoTokens.PruneDeparted( state.Runner?.Scene, state.ConnectedScratch ); }
				finally { state.ConnectedScratch.Clear(); }
			}
			if ( !catchUp && pressure?.Busy() != true ) state.UndoTokens.Sweep( Math.Max( 4, policy.MaxWireUndosPerPlayer / 8 ), true );
		}
		finally
		{
			state.Stepping = false;
		}
	}

	/// <summary>
	/// Runs <see cref="Step"/> once per fixed update, however many callers ask.
	/// </summary>
	public static void TickIfDue() => TickIfDue( false );

	/// <summary>
	/// Runs <see cref="Step(float, bool)"/> once per fixed update, however many callers ask;
	/// <paramref name="catchUp"/> comes from CircuitTickMeter.BeginTick in the runner.
	/// </summary>
	public static void TickIfDue( bool catchUp, CircuitFixedPressure pressure = null )
	{
		var now = Time.NowDouble;
		if ( now == state.LastTickTime ) return;

		state.LastTickTime = now;
		StepMeasured( Time.Delta, catchUp, pressure );
	}

	/// <summary>
	/// <paramref name="viewer"/> now watches <paramref name="target"/> (null: nothing). Their tool
	/// gets its readout on the next readout tick and again whenever it changes. One watch per player.
	/// </summary>
	public static void Watch( Connection viewer, CircuitComponent target )
	{
		if ( viewer is null ) return;

		if ( state.Watches.TryGetValue( viewer.Id, out var old ) )
		{
			if ( old.Target == target && target.IsValid() ) return;

			Unwatch( viewer.Id );
		}

		if ( !target.IsValid() ) return;

		state.Watches[viewer.Id] = new CircuitWatch { Viewer = viewer, Target = target };
		state.Watched.TryGetValue( target, out var watchers );
		state.Watched[target] = watchers + 1;
		state.Readouts.Add( target );
	}

	/// <summary>
	/// Sends each watcher the readout of the component they watch, when it changed since the last
	/// send (cut to MaxReadoutChars). Only watched components are described, and each readout goes
	/// to its watcher alone.
	/// </summary>
	public static void SendReadouts()
	{
		if ( state.Watches.Count == 0 )
		{
			state.Readouts.Clear();
			return;
		}

		var max = CircuitPolicy.Current().MaxReadoutChars;
		List<Guid> gone = null;
		foreach ( var watch in state.Watches.Values )
		{
			var target = watch.Target;
			if ( !target.IsValid() || watch.Viewer is null || Connection.Find( watch.Viewer.Id ) is null )
			{
				gone ??= new List<Guid>();
				gone.Add( watch.Viewer?.Id ?? Guid.Empty );
				continue;
			}

			// A running Pulse can change frequency without changing either port.
			// Recheck watched Pulses at the normal readout cadence, then deduplicate below.
			if ( watch.Last is not null && target is not CircuitPulseGate && !state.Readouts.Contains( target ) ) continue;

			var text = state.Inert.Contains( target ) ? InertText : target.Describe();
			if ( max > 0 && text.Length > max ) text = text.Substring( 0, Math.Max( 0, max - 1 ) ) + "…";
			if ( text == watch.Last ) continue;

			watch.Last = text;
			target.SendReadout( watch.Viewer, text );
		}

		if ( gone is not null )
		{
			foreach ( var id in gone ) Unwatch( id );
		}

		state.Readouts.Clear();
	}

	/// <summary>
	/// Checks every live component now: forgets dead ones, drops wires whose source or link is
	/// gone (resetting the inputs they fed) and re-reads owners. The tick does this a slice at a
	/// time (<see cref="CircuitPolicySettings.PruneComponentsPerTick"/>); host code and tests call
	/// this to tidy up at once.
	/// </summary>
	public static void Prune()
	{
		foreach ( var component in state.Live.ToArray() ) Check( component );

		var held = state.SweepBuffer;
		state.Inert.Slice( 0, state.Inert.Count, held );
		foreach ( var component in held )
		{
			if ( Gone( component ) ) state.Inert.Remove( component );
		}

		held.Clear();

		foreach ( var source in state.Listeners.Keys.ToArray() )
		{
			if ( Gone( source ) ) DropListeners( source );
		}

		RefreshRecent();
	}

	/// <summary>Read the remaining connections after an edit, undo or source loss.</summary>
	public static bool RefreshInput( CircuitComponent target, string input )
	{
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) || !wire.IsLive ) continue;
			if ( wire.Combine != CircuitCombine.Single ) return Fold( target, input, wire.Combine );
			if ( wire.Source is CircuitComponent source ) return Deliver( target, input, source, source.Output( wire.Output ) );
		}
		return ResetInput( target, input );
	}

	/// <summary>
	/// Puts an input back to its unwired value. Returns whether it changed.
	/// </summary>
	public static bool ResetInput( CircuitComponent component, string inputId )
	{
		if ( component is CircuitWirelessRadio radio ) CircuitBus.ReleaseRadio( radio, inputId );
		var port = component.Ports.FindInput( inputId );
		if ( component is CircuitLamp lamp && port?.Id == "Level" ) return lamp.ResetLevel();
		return port is not null && component.Accept( port.Id, port.Empty );
	}

	/// <summary>
	/// Counts <paramref name="component"/>'s wires again under its owner, after wires were added or
	/// removed. CircuitWiring and the chip host call this; the sweep and Attach do too.
	/// </summary>
	public static void Recount( CircuitComponent component )
	{
		if ( component is null ) return;

		CircuitPinFeeds.Changed( component );
		var wired = component.ListWiredInputs();
		if ( component.WiredInputs != wired ) component.WiredInputs = wired;

		// The client drawer reads this: each distinct live source's object id.
		var sources = component.ListWireSources();
		if ( component.WireSources != sources ) component.WireSources = sources;

		// The wire tool reads this: every wire touching the component, both directions, and the
		// same list on the parts feeding it (their outgoing ends changed with this one's wires).
		SetWireEnds( component );
		RefreshSourceEnds( component );

		if ( !state.Entries.TryGetValue( component, out var entry ) ) return;

		var wires = component.Wires.Count;
		if ( wires == 0 && entry.Wires > 0 ) CircuitKindSync.Emptied( entry );
		CircuitKindSync.Changed( component, entry );
		Count( state.WiresByOwner, entry.Owner, wires - entry.Wires );
		entry.Wires = wires;
		if ( entry.Sample is null ) return;
		if ( KeepsLevels( component ) ) FinishDoorSources( component, entry, null );
		else if ( !SameSample( component, entry.Sample ) ) CancelSample( component, entry );
	}

	// The synced ends list of one component: its incoming wires plus the wires leaving its
	// outputs (the components that listen to it, each walked for its own wires). At most
	// CircuitWireEnds.Max ends per direction, so a whole server of wires can't bloat one string.
	static void SetWireEnds( CircuitComponent component )
	{
		var ends = ListWireEnds( component );
		if ( component.WireEnds != ends ) component.WireEnds = ends;
		var modes = CircuitAggregate.Modes( component );
		if ( component.WireModes != modes ) component.WireModes = modes;
	}

	// A mixed target needs a row per wire, even for repeated sources and plain siblings.
	static string ListWirePaints( CircuitComponent component )
	{
		var rows = new List<string>();
		foreach ( var wire in component.Wires )
		{
			if ( wire is null || !wire.IsLive ) continue;
			var paint = wire.Route?.Paint ?? 0;
			if ( paint < 0 || paint > 9 ) paint = 0;
			rows.Add( wire.Source.GameObject.Id.ToString( "N" ) + ":" + paint );
		}
		return string.Join( " ", rows );
	}

	// The parts feeding this component list their outgoing ends on themselves — both the sources
	// of its remaining wires and every source in the reverse map (a listener lingers after its
	// last wire to this component is removed, so a removed wire's source still gets refreshed).
	// Refreshes them directly (never through Recount), so a change can't cascade along a chain.
	static void RefreshSourceEnds( CircuitComponent component )
	{
		state.Sources.TryGetValue( component, out var sources );
		var painted = false;
		foreach ( var wire in component.Wires )
		{
			if ( wire is null || !wire.IsLive || wire.Source is not CircuitComponent source || !source.IsValid() ) continue;
			if ( wire.Route is not null && wire.Route.Paint > 0 && wire.Route.Paint <= 9 ) painted = true;
			// Listed sources get their turn below, once each, however many wires they have here.
			if ( source == component || (sources is not null && sources.Contains( source )) ) continue;

			SetWireEnds( source );
		}

		if ( painted || !string.IsNullOrEmpty( component.WirePaints ) )
		{
			var paints = painted ? ListWirePaints( component ) : "";
			if ( component.WirePaints != paints ) component.WirePaints = paints;
		}

		if ( sources is null ) return;

		foreach ( var source in sources )
		{
			if ( !source.IsValid() || source == component ) continue;

			SetWireEnds( source );
		}
	}

	// "in:<input>=<sourceId>/<output>" per incoming wire, then "out:<output>=<targetId>/<input>"
	// per wire leaving this component's outputs, space separated, at most CircuitWireEnds.Max
	// items each way.
	static string ListWireEnds( CircuitComponent component )
	{
		var ends = new List<string>();
		var incoming = 0;

		foreach ( var wire in component.Wires )
		{
			if ( incoming >= CircuitWireEnds.Max ) break;
			if ( wire is null || !wire.IsLive || string.IsNullOrEmpty( wire.Input ) ) continue;

			var source = wire.Source;
			if ( source is null || source.GameObject is null || source.GameObject.IsDestroyed ) continue;

			ends.Add( $"in:{wire.Input}={source.GameObject.Id}/{wire.Output}" );
			incoming++;
		}

		if ( state.Listeners.TryGetValue( component, out var targets ) )
		{
			var outgoing = 0;
			foreach ( var target in targets )
			{
				if ( outgoing >= CircuitWireEnds.Max ) break;
				if ( !target.IsValid() ) continue;

				foreach ( var wire in target.Wires )
				{
					if ( outgoing >= CircuitWireEnds.Max ) break;
					if ( wire is null || wire.Source != component || string.IsNullOrEmpty( wire.Output ) ) continue;
					if ( target.GameObject is null || target.GameObject.IsDestroyed ) continue;

					ends.Add( $"out:{wire.Output}={target.GameObject.Id}/{wire.Input}" );
					outgoing++;
				}
			}
		}

		return ends.Count == 0 ? "" : string.Join( " ", ends );
	}

	/// <summary>
	/// The owner id a live component is counted under (Guid.Empty: nobody's), or its owner now
	/// when it isn't live.
	/// </summary>
	public static Guid OwnerOf( CircuitComponent component )
	{
		if ( component is null ) return Guid.Empty;
		return state.Entries.TryGetValue( component, out var entry ) ? entry.Owner : OwnerKey( component );
	}

	/// <summary>
	/// How many live components <paramref name="owner"/> has. O(1) (plus re-reading the owners of
	/// components that attached without one in the last moments).
	/// </summary>
	public static int OwnedBy( Guid owner )
	{
		RefreshRecent();
		return state.OwnedCount.TryGetValue( owner, out var count ) ? count : 0;
	}

	/// <summary>
	/// How many wires feed <paramref name="owner"/>'s live components. O(1), like <see cref="OwnedBy"/>.
	/// </summary>
	public static int WiresOf( Guid owner )
	{
		RefreshRecent();
		return state.WiresByOwner.TryGetValue( owner, out var count ) ? count : 0;
	}

	/// <summary>
	/// Counts one physics query for <paramref name="component"/>'s owner against this tick's
	/// budget (PhysicsQueriesPerOwnerPerTick and PhysicsQueriesPerTick). Returns whether it may run.
	/// </summary>
	public static bool Query( CircuitComponent component ) => QueryFor( OwnerOf( component ) );

	/// <summary>
	/// Counts one physics query for <paramref name="owner"/> against this tick's budget.
	/// </summary>
	public static bool QueryFor( Guid owner )
	{
		var limits = CircuitPolicy.Current().Components;
		return state.Physics.TryUse( owner, limits.PhysicsQueriesPerOwnerPerTick, limits.PhysicsQueriesPerTick );
	}

	/// <summary>
	/// Whether one more physics query for <paramref name="owner"/> fits this tick, without counting it.
	/// </summary>
	public static bool CanQueryFor( Guid owner )
	{
		var limits = CircuitPolicy.Current().Components;
		return state.Physics.Fits( owner, limits.PhysicsQueriesPerOwnerPerTick, limits.PhysicsQueriesPerTick );
	}

	static void Think( float delta )
	{
		var thinkers = state.Thinkers;
		var total = thinkers.Count;
		if ( total == 0 ) return;

		var buffer = state.Buffer;
		thinkers.Slice( (int)(state.Tick % total), total, buffer );
		for ( var i = 0; i < buffer.Count; i++ )
		{
			var component = buffer[i];
			if ( !component.IsValid() || !state.Entries.ContainsKey( component ) ) continue;

			try
			{
				component.RunThink( delta );
			}
			catch ( Exception exception )
			{
				Log.Warning( $"Circuit component {component.GameObject?.Name} failed to think: {exception.Message}" );
			}
		}

		buffer.Clear();
	}

	static void EmitNative()
	{
		var buffer = state.Buffer;
		state.Emitters.Slice( 0, state.Emitters.Count, buffer );
		for ( var i = 0; i < buffer.Count; i++ )
		{
			var component = buffer[i];
			if ( !component.IsValid() || !component.EmitNative() ) state.Emitters.Remove( component );
		}

		buffer.Clear();
	}

	/// <summary>The host's record of a live component, or null.</summary>
	public static CircuitComponentEntry Entry( CircuitComponent component ) =>
		state.Entries.TryGetValue( component, out var entry ) ? entry : null;

	static void Requeue()
	{
		var held = state.Deferred;
		var total = held.Count;
		if ( total == 0 ) return;

		// From a rotating start, so the same owners aren't always first when the budget runs short.
		var buffer = state.Buffer;
		buffer.Clear();
		var start = (int)(state.Tick % total);
		for ( var i = 0; i < total; i++ ) buffer.Add( held[(start + i) % total] );
		held.Clear();
		state.DeferredSet.Clear();

		foreach ( var component in buffer ) MarkDirty( component );
		buffer.Clear();
	}

	// Inputs of deleted parts go back to unwired in the next tick, not when the sweep comes round: up to half the
	// gate lane, always at least one, the rest next tick. Their wires are dead already and deliver nothing.
	static void ClearOrphans()
	{
		var gates = state.Gates;
		var share = gates.LimitMs / 2;
		var spent = 0.0;
		var first = true;
		while ( state.Orphans.Count > 0 && (first || gates.LimitMs <= 0 || spent < share && StepRoom()) )
		{
			first = false;
			var part = state.Orphans.Take();
			if ( Gone( part ) || !state.Entries.ContainsKey( part ) ) continue;
			var mark = gates.Mark();
			var before = gates.Spent;
			PruneWires( part );
			gates.Charge( mark );
			spent += gates.Spent - before;
		}
	}

	static void Sweep()
	{
		var order = state.Order;
		var total = order.Count;
		if ( total == 0 ) return;

		var per = CircuitPolicy.Current().PruneComponentsPerTick;
		var count = per <= 0 ? total : Math.Min( per, total );
		var slice = state.SweepBuffer;
		var start = state.SweepCursor;
		order.Slice( start, count, slice );

		// In a quarter of the gate lane, in batches of PruneBatch: it runs first and has something to do every
		// tick, so with the whole lane it would leave live values and gates nothing. The rest carries on next tick.
		var gates = state.Gates;
		var share = gates.LimitMs / 4;
		var spent = 0.0;
		var done = 0;
		while ( done < slice.Count && (done == 0 || gates.LimitMs <= 0 || spent < share && StepRoom()) )
		{
			var mark = gates.Mark();
			var grouped = state.Grouping.Spent;
			for ( var end = Math.Min( done + PruneBatch, slice.Count ); done < end; done++ ) Check( slice[done] );
			// Checking groups has a lane of its own and is charged there.
			var took = Math.Max( 0.0, CircuitClock.Now() - mark - (state.Grouping.Spent - grouped) );
			gates.ChargeMs( took );
			spent += took;
		}

		state.SweepCursor = (start + done) % total;
		slice.Clear();
	}

	static void Check( CircuitComponent component )
	{
		if ( Gone( component ) )
		{
			Detach( component );
			return;
		}

		PruneWires( component );
		Rekey( component );
		if ( !state.Entries.TryGetValue( component, out var entry ) ) return;
		CircuitKindSync.Recheck( component, entry );
		if ( component is CircuitLamp lamp && lamp.CheckLevelLink() ) MarkDirty( lamp );
		if ( component.EmitsNative && !state.Emitters.Contains( component ) && component.NativeLinked() ) state.Emitters.Add( component );

		// Recheck source roots within the grouping budget on each sweep.
		if ( component.Wires.Count > 0 ) CircuitGrouping.Verify( component );
	}

	static void CheckDeparted()
	{
		var departed = state.Departed;
		var checks = Math.Min( departed.Count, DepartedChecksPerTick );
		if ( checks == 0 ) return;

		// In the gate lane, in batches of SweepBatch (DepartedChecksPerTick is the fixed cap).
		var gates = state.Gates;
		var mark = gates.Mark();
		var done = 0;
		while ( done < checks && SweepHas( done ) )
		{
			var component = departed.Dequeue();
			done++;
			if ( !state.Entries.ContainsKey( component ) && state.Listeners.ContainsKey( component ) )
			{
				if ( Gone( component ) ) DropListeners( component );
				else departed.Enqueue( component );
			}

			if ( done % SweepBatch == 0 || done == checks )
			{
				gates.Charge( mark );
				mark = gates.Mark();
			}
		}
	}

	static void PruneWires( CircuitComponent component )
	{
		var removed = false;
		for ( var i = component.Wires.Count - 1; i >= 0; i-- )
		{
			var wire = component.Wires[i];
			if ( wire is not null && wire.IsLive ) continue;

			component.Wires.RemoveAt( i );
			removed = true;
			if ( wire is null ) continue;
			wire.Route = null;

			// The roots' group pair may now be redundant; the release queue checks and destroys it
			// a few a step (it never touches a pair that still carries a live wire).
			var sourceRoot = wire.Source?.GameObject?.Root;
			if ( sourceRoot is not null && component.GameObject.IsValid() ) CircuitGrouping.Release( sourceRoot, component.GameObject.Root );

			RefreshInput( component, wire.Input );
			MarkDirty( component );
		}

		if ( removed )
		{
			Recount( component );
			if ( component.GameObject.GetComponent<CircuitCableView>().IsValid() ) CircuitWiring.SyncPaths( component );
		}
	}

	static void Rekey( CircuitComponent component )
	{
		if ( !state.Entries.TryGetValue( component, out var entry ) ) return;

		var owner = OwnerKey( component );
		if ( owner == entry.Owner ) return;

		// Given to a player who is already at their cap (a paste sets the owner just after
		// enabling): it stops working until they have room.
		if ( OverOwnerCap( owner ) )
		{
			Demote( component );
			return;
		}

		Rekey( component, owner );
	}

	/// <summary>
	/// Counts a live component under <paramref name="owner"/> from now on: moves its counts, its
	/// place in the evaluation queues and, for a chip, the owner its time is charged to. The sweep
	/// does this by itself when an owner changes; tests that key a root to a simulated owner
	/// (CircuitOwners) call it to move a component that attached before it was keyed. The sweep reads
	/// the owner again later, so the root must stay keyed (or owned) for the move to stick.
	/// <para>
	/// A gate queued in its old owner's queue moves at once. A chip's turn already queued for this
	/// tick's chip pass does not: it stays in the old owner's turn list, so that run is charged to
	/// the old owner's <c>OwnerTimePerTickMs</c> for this tick. That is accepted on purpose: the
	/// pass walks the turn lists round by round, so moving a machine between them mid-pass could
	/// skip or double-serve a turn; the mischarge lasts exactly one tick (<c>OwnerSpent</c> clears
	/// and <c>Think</c> re-reads the owner every tick) and is bounded by the owner's lane (1 ms).
	/// </para>
	/// </summary>
	public static void Rekey( CircuitComponent component, Guid owner )
	{
		if ( component is null || !state.Entries.TryGetValue( component, out var entry ) || entry.Owner == owner ) return;

		var old = entry.Owner;
		Count( state.OwnedCount, old, -1 );
		Count( state.WiresByOwner, old, -entry.Wires );
		if ( entry.Chip ) Track( state.ChipsByOwner, old, component, false );
		if ( entry.Running ) Track( state.RunningByOwner, old, component, false );
		entry.Owner = owner;
		Count( state.OwnedCount, owner, 1 );
		Count( state.WiresByOwner, owner, entry.Wires );
		if ( entry.Chip ) Track( state.ChipsByOwner, owner, component, true );
		if ( entry.Running ) Track( state.RunningByOwner, owner, component, true );

		// Waiting in the old owner's queue: it moves to the new owner's.
		if ( component is not CircuitChipComponent && state.Queued.Contains( component ) && state.Queues.TryGetValue( old, out var queue ) )
		{
			for ( var i = queue.Count; i > 0; i-- )
			{
				var next = queue.Dequeue();
				if ( next != component ) queue.Enqueue( next );
			}

			state.Queued.Remove( component );
			MarkDirty( component );
		}

		var machine = component is CircuitChipComponent chip ? CircuitChipSystem.Machine( chip ) : null;
		if ( machine is not null ) machine.Owner = owner;
	}

	/// <summary>
	/// What an inert component's readout and a held chip's error say.
	/// </summary>
	public const string InertText = "Too many components (over the Circuit component limit)";

	/// <summary>
	/// Whether <paramref name="component"/> is held inert because its owner (or the server) was at the
	/// component cap when it arrived: it neither evaluates nor thinks until there is room.
	/// </summary>
	public static bool IsInert( CircuitComponent component ) => state.Inert.Contains( component );

	static bool OverCap( Guid owner )
	{
		var total = CircuitPolicy.Current().MaxComponentsTotal;
		return (total > 0 && state.Live.Count >= total) || OverOwnerCap( owner );
	}

	static bool OverOwnerCap( Guid owner )
	{
		var cap = CircuitPolicy.Current().MaxComponentsPerPlayer;
		return owner != Guid.Empty && cap > 0 && state.OwnedCount.TryGetValue( owner, out var owned ) && owned >= cap;
	}

	static void Demote( CircuitComponent component )
	{
		Detach( component );
		Hold( component );
	}

	static void Hold( CircuitComponent component )
	{
		state.Inert.Add( component );
		if ( component is not CircuitChipComponent chip ) return;

		CircuitChipSystem.Removed( chip );
		chip.Error = InertText;
	}

	// A slice of the inert components per tick: forgotten once destroyed, attached once their owner
	// (and the server) has room again.
	static void RetryInert()
	{
		var inert = state.Inert;
		var total = inert.Count;
		if ( total == 0 ) return;

		var count = Math.Min( InertChecksPerTick, total );
		var slice = state.SweepBuffer;
		var start = state.InertCursor;
		inert.Slice( start, count, slice );

		// In the gate lane, one component at a time (attaching is the heavy part). Attaching only
		// queues the evaluation: the step's flush runs it within the same lane.
		var gates = state.Gates;
		var flushing = state.Flushing;
		var done = 0;
		state.Flushing = true;
		try
		{
			while ( done < slice.Count && StepRoom() )
			{
				var component = slice[done];
				done++;
				if ( Gone( component ) )
				{
					inert.Remove( component );
					continue;
				}

				if ( !component.Active || OverCap( OwnerKey( component ) ) ) continue;

				var mark = gates.Mark();
				Attach( component );
				if ( component is CircuitChannelComponent channel ) channel.Rejoin();
				gates.Charge( mark );
			}
		}
		finally
		{
			state.Flushing = flushing;
		}

		state.InertCursor = (start + done) % total;
		slice.Clear();
	}

	static void DropQueue( Guid owner )
	{
		if ( !state.Queues.TryGetValue( owner, out var queue ) || queue.Count > 0 ) return;

		state.Queues.Remove( owner );
		if ( state.SpareQueues.Count < 64 ) state.SpareQueues.Push( queue );
	}

	/// <summary>
	/// Puts a live thinking component to sleep (it skips the think pass) or wakes it. Chips sleep
	/// while they have nothing to do, so a server of idle chips costs nothing per tick.
	/// </summary>
	public static void SetThinking( CircuitComponent component, bool thinking )
	{
		if ( component is null || !component.Thinks || !state.Entries.ContainsKey( component ) ) return;

		if ( thinking ) state.Thinkers.Add( component );
		else state.Thinkers.Remove( component );
	}

	/// <summary>
	/// Marks a live chip as running or not, for <see cref="RunningBy"/>. The chip host calls this
	/// when a program starts and when it stops (halted chips still count: they hold their slot until reset).
	/// </summary>
	public static void SetRunning( CircuitComponent chip, bool running )
	{
		if ( chip is null || !state.Entries.TryGetValue( chip, out var entry ) || entry.Running == running ) return;

		entry.Running = running;
		Track( state.RunningByOwner, entry.Owner, chip, running );
	}

	/// <summary>
	/// Whether a live chip is counted as running.
	/// </summary>
	public static bool IsRunning( CircuitComponent chip ) => chip is not null && state.Entries.TryGetValue( chip, out var entry ) && entry.Running;
	/// <summary>
	/// How many live chips <paramref name="owner"/> has, running or not. O(that owner's chips),
	/// never a walk of the scene; a chip already destroyed but not yet detached doesn't count.
	/// </summary>
	public static int ChipsBy( Guid owner, CircuitComponent except = null )
	{
		RefreshRecent();
		return state.ChipsByOwner.TryGetValue( owner, out var chips ) ? Valid( chips, except ) : 0;
	}

	/// <summary>
	/// How many running chips <paramref name="owner"/> has, not counting <paramref name="except"/>.
	/// O(that owner's running chips).
	/// </summary>
	public static int RunningBy( Guid owner, CircuitComponent except = null )
	{
		RefreshRecent();
		return state.RunningByOwner.TryGetValue( owner, out var chips ) ? Valid( chips, except ) : 0;
	}

	static int Valid( HashSet<CircuitComponent> chips, CircuitComponent except )
	{
		var count = 0;
		foreach ( var chip in chips )
		{
			if ( chip != except && !Gone( chip ) ) count++;
		}

		return count;
	}

	static void Track( Dictionary<Guid, HashSet<CircuitComponent>> sets, Guid owner, CircuitComponent component, bool add )
	{
		if ( !sets.TryGetValue( owner, out var set ) )
		{
			if ( !add ) return;

			set = new HashSet<CircuitComponent>();
			sets[owner] = set;
		}

		if ( add ) set.Add( component );
		else
		{
			set.Remove( component );
			if ( set.Count == 0 ) sets.Remove( owner );
		}
	}

	static void RefreshRecent() => RefreshRecent( int.MaxValue );

	static void RefreshRecent( int max )
	{
		var recent = state.Recent;
		var stop = Math.Max( 0, recent.Count - Math.Max( 0, max ) );
		for ( var i = recent.Count - 1; i >= stop; i-- )
		{
			var component = recent[i];
			var keep = false;
			if ( component.IsValid() && state.Entries.TryGetValue( component, out var entry ) )
			{
				Rekey( component );
				keep = entry.Owner == Guid.Empty && state.Tick - entry.AttachedAt <= RecentTicks;
			}

			if ( keep ) continue;

			recent[i] = recent[recent.Count - 1];
			recent.RemoveAt( recent.Count - 1 );
		}
	}

	static void Unwatch( Guid viewer )
	{
		if ( !state.Watches.TryGetValue( viewer, out var watch ) ) return;

		state.Watches.Remove( viewer );
		var target = watch.Target;
		if ( target is null || !state.Watched.TryGetValue( target, out var watchers ) ) return;

		if ( watchers <= 1 ) state.Watched.Remove( target );
		else state.Watched[target] = watchers - 1;
	}

	static void Touched( CircuitComponent component )
	{
		if ( state.Watched.Count > 0 && state.Watched.ContainsKey( component ) ) state.Readouts.Add( component );
	}

	static void DropListeners( CircuitComponent source )
	{
		if ( !state.Listeners.TryGetValue( source, out var targets ) ) return;

		foreach ( var target in targets )
		{
			if ( state.Sources.TryGetValue( target, out var sources ) ) sources.Remove( source );
			if ( state.Entries.TryGetValue( target, out var entry ) ) state.Orphans.Add( target, entry.Owner );
		}

		state.Listeners.Remove( source );
	}

	static bool Gone( CircuitComponent component ) => !component.IsValid() || component.GameObject is null || component.GameObject.IsDestroyed;

	// The owner a component counts under: its Ownable owner, or the simulated owner a test keyed its
	// root to (CircuitOwners; production never writes there).
	// Read when a part attaches, in the ticks after that and on every sweep, so this is also where a part's
	// having an owner is remembered for when that player is away.
	static Guid OwnerKey( CircuitComponent component )
	{
		if ( !component.IsValid() ) return Guid.Empty;
		var owner = component.Owner;
		CircuitPinFeeds.Note( component, owner );
		return CircuitOwners.KeyOf( component.GameObject, owner?.Id ?? Guid.Empty );
	}

	static void Count( Dictionary<Guid, int> counts, Guid key, int by )
	{
		if ( by == 0 ) return;

		counts.TryGetValue( key, out var count );
		count += by;
		if ( count <= 0 ) counts.Remove( key );
		else counts[key] = count;
	}

	static void EnsureRunner( CircuitComponent component )
	{
		if ( state.Runner.IsValid() && state.Runner.Scene == component.Scene ) return;

		// A new scene: removals queued in the old one are forgotten.
		CircuitRemoval.Forget( component.Scene );
		// Chip programs are built again, so a reload between two plays never leaves stale ones unnoticed.
		var chips = CircuitChipSystem.State();
		chips.LibraryForGeneration = null;
		chips.Canary = null;
		CircuitChipSystem.ClearCache();
		state.Runner = CircuitTickRunner.Ensure( component.Scene );
	}

	// Parts whose saved state a wire's edge would change: a wire that arrives high with a paste or a load is the
	// level they rested at, not a new command.
	static bool KeepsLevels( CircuitComponent part ) => part is CircuitDoorDevice or CircuitButton;

	static void SampleRestored( CircuitComponent part, string input )
	{
		if ( part is CircuitDoorDevice door ) door.SampleRestoredInput( input );
		else if ( part is CircuitButton button ) button.SampleRestoredInput( input );
	}

	// Devices evaluate as soon as they arrive, whatever is wired into them, so a gate can wait for their first
	// value. Gates may wait themselves and a chip may never run: those count only without inputs.
	static bool StartsAlone( CircuitComponent source ) => source.Ports.Inputs.Count == 0 ||
		source is not CircuitChipComponent && !string.IsNullOrEmpty( source.CatalogId ) &&
		!source.CatalogId.StartsWith( "gate.", StringComparison.Ordinal );

	// A fresh root can already resolve a sibling whose GameObject is still disabled.
	// Only wait for devices. Never introduce a dependency through a gate loop.
	static bool PendingSource( CircuitWire wire, int bit )
	{
		if ( bit == 0 || wire is null || !wire.IsLive || wire.Source is not CircuitComponent source ||
			!source.Enabled || !StartsAlone( source ) || state.Inert.Contains( source ) ) return false;
		if ( state.Entries.TryGetValue( source, out var entry ) ) return !entry.Evaluated;
		return !source.GameObject.Enabled && !source.GameObject.Network.Active;
	}

	static bool PendingInput( CircuitComponent gate, CircuitWire first, int bit )
	{
		if ( bit == 0 || first is null ) return false;
		if ( first.Combine == CircuitCombine.Single ) return PendingSource( first, bit );
		foreach ( var wire in gate.Wires )
			if ( wire is not null && string.Equals( first.Input, wire.Input, StringComparison.OrdinalIgnoreCase ) &&
				PendingSource( wire, bit ) ) return true;
		return false;
	}

	// A staged restore may have unresolved rows before the first usable driver.
	// Keep disabled but valid sources: PendingInput must still wait for their first evaluation.
	static CircuitWire SampleWire( CircuitComponent gate, string input )
	{
		foreach ( var wire in gate.Wires )
			if ( wire is not null && string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) && wire.IsLive )
				return wire;
		return null;
	}

	static void BeginSample( CircuitComponent gate, int inputs, string first, string second )
	{
		if ( (inputs & 3) == 0 ) return;
		var firstWire = SampleWire( gate, first );
		var secondWire = second is null ? null : SampleWire( gate, second );
		var reset = SampleWire( gate, "Reset" );
		var waitFirst = PendingInput( gate, firstWire, inputs & 1 );
		var waitSecond = PendingInput( gate, secondWire, inputs & 2 );
		if ( firstWire is null || (!waitFirst && !gate.Input( first ).IsOn) ) inputs &= ~1;
		if ( gate is CircuitCounterGate )
		{
			if ( secondWire is null || (!waitSecond && !gate.Input( second ).IsOn) ) inputs &= ~2;
			if ( (inputs & 3) == 0 ) return;
		}
		else if ( (inputs & 1) == 0 ) return;

		// A single clock needs no barrier of its own. Two copied counter directions
		// must settle together so equal opposing edges cannot pulse a listener.
		var pair = gate is CircuitCounterGate && (inputs & 3) == 3 && (waitFirst || waitSecond);
		if ( !pair && !(gate is CircuitLatchGate && waitSecond) && !PendingInput( gate, reset, inputs & 4 ) ) return;
		var sample = new CircuitMemorySample { Inputs = inputs, First = firstWire, Second = secondWire, Reset = reset };
		if ( !string.IsNullOrEmpty( gate.WireModes ) )
		{
			sample.Combined = new List<CircuitWire>( gate.Wires.Count );
			foreach ( var wire in gate.Wires )
				if ( wire?.IsLive == true ) sample.Combined.Add( wire );
		}
		state.Entries[gate].Sample = sample;
	}

	static bool SameSample( CircuitComponent gate, CircuitMemorySample sample )
	{
		if ( sample.Combined is not null )
		{
			var index = 0;
			foreach ( var wire in gate.Wires )
			{
				if ( wire?.IsLive != true ) continue;
				if ( index >= sample.Combined.Count || wire != sample.Combined[index++] ) return false;
			}
			return index == sample.Combined.Count && !string.IsNullOrEmpty( gate.WireModes );
		}
		if ( !string.IsNullOrEmpty( gate.WireModes ) || SampleWire( gate, "Reset" ) != sample.Reset ) return false;
		if ( gate is CircuitLatchGate ) return SampleWire( gate, "Store" ) == sample.First && SampleWire( gate, "Data" ) == sample.Second;
		if ( gate is CircuitToggleGate ) return SampleWire( gate, "In" ) == sample.First;
		return SampleWire( gate, "Increment" ) == sample.First && SampleWire( gate, "Decrement" ) == sample.Second;
	}

	static void CancelSample( CircuitComponent gate, CircuitComponentEntry entry )
	{
		if ( gate is CircuitLatchGate latch ) latch.DiscardInitialEdge();
		else if ( gate is CircuitToggleGate toggle ) toggle.DiscardInitialEdge();
		else if ( gate is CircuitCounterGate counter ) counter.DiscardInitialEdge( entry.Sample.Inputs );
		entry.Sample = null;
	}

	// A fitted door or a button never blocks other controls. Retire just the restored
	// wires from this source, including zero-to-zero, or prune removed rows on recount.
	static void FinishDoorSources( CircuitComponent door, CircuitComponentEntry entry, CircuitComponent source )
	{
		var pending = entry.Sample.Combined;
		for ( int i = pending.Count - 1; i >= 0; i-- )
		{
			var wire = pending[i];
			if ( source is null ? !wire.IsLive || !door.Wires.Contains( wire ) : wire.Source == source )
				pending.RemoveAt( i );
		}
		if ( pending.Count == 0 ) entry.Sample = null;
	}

	static bool Waiting( CircuitComponent gate, CircuitComponentEntry entry )
	{
		var sample = entry.Sample;
		if ( !SameSample( gate, sample ) )
		{
			CancelSample( gate, entry );
			return false;
		}
		if ( !gate.Input( "Reset" ).IsOn )
		{
			var reset = PendingInput( gate, sample.Reset, sample.Inputs & 4 );
			var first = PendingInput( gate, sample.First, sample.Inputs & 1 );
			var second = PendingInput( gate, sample.Second, sample.Inputs & 2 );
			if ( gate is CircuitLatchGate latch && (latch.Store || first) && (second || reset) ) return true;
			if ( gate is CircuitToggleGate toggle && (toggle.In || first) && reset ) return true;
			if ( gate is CircuitCounterGate counter )
			{
				// A delivered low retires only that direction. A later press is live.
				if ( !first && !counter.Increment ) sample.Inputs &= ~1;
				if ( !second && !counter.Decrement ) sample.Inputs &= ~2;
				var pending = sample.Inputs & 3;
				if ( pending != 0 && (first || second || reset) )
				{
					if ( pending != 3 ) counter.EvaluateLiveInputs( pending );
					return true;
				}
			}
		}
		entry.Sample = null;
		return false;
	}

	static void Evaluate( CircuitComponent component, CircuitComponentEntry entry )
	{
		try
		{
			if ( entry.Sample is not null && !KeepsLevels( component ) && Waiting( component, entry ) ) return;
			component.RunEvaluate();
			if ( entry.Evaluated ) return;
			entry.Evaluated = true;
			// OutputChanged skips zero-to-zero. Wake only existing first-sample listeners.
			if ( !state.Listeners.TryGetValue( component, out var targets ) || !StartsAlone( component ) ) return;
			foreach ( var target in targets )
			{
				if ( !state.Entries.TryGetValue( target, out var other ) || other.Sample is null ) continue;
				if ( KeepsLevels( target ) ) FinishDoorSources( target, other, component );
				else MarkDirty( target );
			}
		}
		catch ( Exception exception )
		{
			Log.Warning( $"Circuit component {component.GameObject?.Name} failed to evaluate: {exception.Message}" );
		}
	}
}
