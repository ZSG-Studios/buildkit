//
// Host only. Delivers values along Circuit wires.
//

/// <summary>
/// Runs Circuit on the host. When an output changes, the new value goes down each of its wires;
/// an input that really changed queues its component to evaluate. The queue is worked through
/// at once, one component per owner in turn, so a chain of gates settles in the same tick and a
/// busy owner can't starve the others. Each component evaluates at most
/// <see cref="CircuitPolicySettings.MaxEvaluationsPerTick"/> times per tick and each owner at most
/// <see cref="CircuitPolicySettings.MaxWorkPerOwnerPerTick"/> times: a feedback loop carries on next
/// tick instead of hanging the server. Once per tick (driven by one <see cref="CircuitTickRunner"/>),
/// thinking components run from a rotating start, a slice of components is swept for dead wires,
/// Number/Bool outputs are re-sent to stock Sandbox inputs that are wired, and watched readouts
/// are sent to their watchers. Per-owner counts are kept as components attach and detach, so no
/// check walks the scene.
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
	/// The system's bookkeeping, for tests and diagnostics.
	/// </summary>
	public static CircuitSystemState State() => state;

	/// <summary>
	/// A component came alive: record it, listen to its sources, take their current values and evaluate it.
	/// </summary>
	public static void Attach( CircuitComponent component )
	{
		if ( !component.IsValid() ) return;

		EnsureRunner( component );
		if ( !state.Entries.ContainsKey( component ) )
		{
			var entry = new CircuitComponentEntry { Owner = OwnerKey( component ), AttachedAt = state.Tick, Chip = component is CircuitChipComponent };
			state.Entries[component] = entry;
			state.Live.Add( component );
			state.Order.Add( component );
			if ( component.Thinks ) state.Thinkers.Add( component );
			if ( component.EmitsNative && component.NativeLinked() ) state.Emitters.Add( component );
			Count( state.OwnedCount, entry.Owner, 1 );
			if ( entry.Chip ) Track( state.ChipsByOwner, entry.Owner, component, true );
			if ( entry.Owner == Guid.Empty ) state.Recent.Add( component );
		}

		foreach ( var wire in component.Wires )
		{
			if ( wire is null || !wire.IsLive || wire.Source is not CircuitComponent source ) continue;

			Listen( source, component );
			var value = source.Output( wire.Output );
			if ( value is not null ) component.Accept( wire.Input, value );
		}

		Recount( component );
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

		if ( state.Entries.TryGetValue( component, out var entry ) )
		{
			state.Entries.Remove( component );
			Count( state.OwnedCount, entry.Owner, -1 );
			Count( state.WiresByOwner, entry.Owner, -entry.Wires );
			if ( entry.Chip ) Track( state.ChipsByOwner, entry.Owner, component, false );
			if ( entry.Running ) Track( state.RunningByOwner, entry.Owner, component, false );
		}

		state.Live.Remove( component );
		state.Order.Remove( component );
		state.Thinkers.Remove( component );
		state.Emitters.Remove( component );
		state.Readouts.Remove( component );

		if ( state.Sources.TryGetValue( component, out var sources ) )
		{
			foreach ( var source in sources )
			{
				if ( state.Listeners.TryGetValue( source, out var listeners ) ) listeners.Remove( component );
			}

			state.Sources.Remove( component );
		}

		if ( state.Listeners.ContainsKey( component ) )
		{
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

				if ( target.Accept( wire.Input, port.Value ) ) MarkDirty( target );
			}
		}

		Flush();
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
			state.Listeners[source] = listeners = new HashSet<CircuitComponent>();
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

		if ( !state.Queues.TryGetValue( entry.Owner, out var queue ) )
			state.Queues[entry.Owner] = queue = new Queue<CircuitComponent>();
		queue.Enqueue( component );
		if ( state.ReadySet.Add( entry.Owner ) ) state.Ready.Enqueue( entry.Owner );
	}

	/// <summary>
	/// Evaluates queued components, one per owner in turn, until the queues are empty or the loop
	/// guard and work budgets hold the rest for next tick. Does nothing when called from inside an
	/// evaluation.
	/// </summary>
	public static void Flush()
	{
		if ( state.Flushing ) return;

		var policy = CircuitPolicy.Current();
		var perOwner = policy.MaxWorkPerOwnerPerTick;
		state.Flushing = true;
		try
		{
			while ( state.Ready.Count > 0 )
			{
				var owner = state.Ready.Dequeue();
				if ( !state.Queues.TryGetValue( owner, out var queue ) || queue.Count == 0 )
				{
					state.ReadySet.Remove( owner );
					continue;
				}

				var component = queue.Dequeue();
				if ( queue.Count > 0 ) state.Ready.Enqueue( owner );
				else state.ReadySet.Remove( owner );

				state.Queued.Remove( component );
				if ( !component.IsValid() || !state.Entries.ContainsKey( component ) ) continue;

				state.Evaluations.TryGetValue( component, out var count );
				state.WorkByOwner.TryGetValue( owner, out var spent );
				if ( count >= policy.MaxEvaluationsPerTick || state.Work >= policy.MaxWorkPerTick || (perOwner > 0 && spent >= perOwner) )
				{
					if ( state.DeferredSet.Add( component ) ) state.Deferred.Add( component );
					continue;
				}

				state.Evaluations[component] = count + 1;
				state.WorkByOwner[owner] = spent + 1;
				state.Work++;
				Evaluate( component );
			}
		}
		finally
		{
			state.Flushing = false;
		}
	}

	/// <summary>
	/// Runs one tick of <paramref name="delta"/> seconds: resets the loop guard and budgets, sweeps
	/// a slice of components for dead wires, evaluates what was held back, runs thinking components
	/// (from a rotating start) and the chip pass, re-sends wired native outputs and sends watched
	/// readouts. The runner calls this once per fixed update; tests call it directly.
	/// </summary>
	public static void Step( float delta )
	{
		state.Tick++;
		state.Work = 0;
		state.Evaluations.Clear();
		state.WorkByOwner.Clear();
		state.Physics.Clear();

		Sweep();
		CheckDeparted();
		Requeue();
		Flush();

		Think( delta );
		state.AfterThink?.Invoke( delta );
		Flush();

		EmitNative();

		var every = Math.Max( 1, CircuitPolicy.Current().ReadoutEveryTicks );
		if ( state.Tick % every == 0 ) SendReadouts();
	}

	/// <summary>
	/// Runs <see cref="Step"/> once per fixed update, however many callers ask.
	/// </summary>
	public static void TickIfDue()
	{
		var now = Time.NowDouble;
		if ( now == state.LastTickTime ) return;

		state.LastTickTime = now;
		Step( Time.Delta );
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

			if ( watch.Last is not null && !state.Readouts.Contains( target ) ) continue;

			var text = target.Describe();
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

		foreach ( var source in state.Listeners.Keys.ToArray() )
		{
			if ( Gone( source ) ) DropListeners( source );
		}

		RefreshRecent();
	}

	/// <summary>
	/// Puts an input back to its unwired value. Returns whether it changed.
	/// </summary>
	public static bool ResetInput( CircuitComponent component, string inputId )
	{
		var port = component.Ports.FindInput( inputId );
		return port is not null && component.Accept( port.Id, CircuitValue.Default( port.Type ) );
	}

	/// <summary>
	/// Counts <paramref name="component"/>'s wires again under its owner, after wires were added or
	/// removed. CircuitWiring and the chip host call this; the sweep and Attach do too.
	/// </summary>
	public static void Recount( CircuitComponent component )
	{
		if ( component is null || !state.Entries.TryGetValue( component, out var entry ) ) return;

		var wires = component.Wires.Count;
		Count( state.WiresByOwner, entry.Owner, wires - entry.Wires );
		entry.Wires = wires;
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

	static void Sweep()
	{
		var order = state.Order;
		var total = order.Count;
		if ( total == 0 ) return;

		var per = CircuitPolicy.Current().PruneComponentsPerTick;
		var count = per <= 0 ? total : Math.Min( per, total );
		var slice = state.SweepBuffer;
		order.Slice( state.SweepCursor, count, slice );
		state.SweepCursor = (state.SweepCursor + count) % total;

		for ( var i = 0; i < slice.Count; i++ ) Check( slice[i] );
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
		if ( component.EmitsNative && !state.Emitters.Contains( component ) && component.NativeLinked() ) state.Emitters.Add( component );
	}

	static void CheckDeparted()
	{
		var departed = state.Departed;
		var checks = Math.Min( departed.Count, DepartedChecksPerTick );
		for ( var i = 0; i < checks; i++ )
		{
			var component = departed.Dequeue();
			if ( state.Entries.ContainsKey( component ) || !state.Listeners.ContainsKey( component ) ) continue;

			if ( Gone( component ) ) DropListeners( component );
			else departed.Enqueue( component );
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

			if ( component.WireInto( wire.Input ) is null && ResetInput( component, wire.Input ) )
				MarkDirty( component );
		}

		if ( removed ) Recount( component );
	}

	static void Rekey( CircuitComponent component )
	{
		if ( !state.Entries.TryGetValue( component, out var entry ) ) return;

		var owner = OwnerKey( component );
		if ( owner == entry.Owner ) return;

		Count( state.OwnedCount, entry.Owner, -1 );
		Count( state.WiresByOwner, entry.Owner, -entry.Wires );
		if ( entry.Chip ) Track( state.ChipsByOwner, entry.Owner, component, false );
		if ( entry.Running ) Track( state.RunningByOwner, entry.Owner, component, false );
		entry.Owner = owner;
		Count( state.OwnedCount, owner, 1 );
		Count( state.WiresByOwner, owner, entry.Wires );
		if ( entry.Chip ) Track( state.ChipsByOwner, owner, component, true );
		if ( entry.Running ) Track( state.RunningByOwner, owner, component, true );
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

	static void RefreshRecent()
	{
		var recent = state.Recent;
		for ( var i = recent.Count - 1; i >= 0; i-- )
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
		}

		state.Listeners.Remove( source );
	}

	static bool Gone( CircuitComponent component ) => !component.IsValid() || component.GameObject is null || component.GameObject.IsDestroyed;

	static Guid OwnerKey( CircuitComponent component ) => component.IsValid() ? component.Owner?.Id ?? Guid.Empty : Guid.Empty;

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

		state.Runner = CircuitTickRunner.Ensure( component.Scene );
	}

	static void Evaluate( CircuitComponent component )
	{
		try
		{
			component.RunEvaluate();
		}
		catch ( Exception exception )
		{
			Log.Warning( $"Circuit component {component.GameObject?.Name} failed to evaluate: {exception.Message}" );
		}
	}
}
