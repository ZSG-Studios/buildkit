//
// Host only. Delivers values along Circuit wires.
//

/// <summary>
/// Runs Circuit on the host. When an output changes, the new value goes down each of its wires;
/// an input that really changed queues its component to evaluate. The queue is worked through
/// at once, so a chain of gates settles in the same tick, but each component evaluates at most
/// <see cref="CircuitPolicySettings.MaxEvaluationsPerTick"/> times per tick: a feedback loop
/// carries on next tick instead of hanging the server. Once per tick, thinking components (time
/// gates) run, dead wires are pruned and Number/Bool outputs are re-sent to stock Sandbox inputs.
/// </summary>
public static class CircuitSystem
{
	static readonly CircuitSystemState state = new();

	/// <summary>
	/// The system's bookkeeping, for tests and diagnostics.
	/// </summary>
	public static CircuitSystemState State() => state;

	/// <summary>
	/// A component came alive: listen to its sources, take their current values and evaluate it.
	/// </summary>
	public static void Attach( CircuitComponent component )
	{
		if ( !component.IsValid() ) return;

		state.Live.Add( component );
		foreach ( var wire in component.Wires.ToArray() )
		{
			if ( wire is null || !wire.IsLive || wire.Source is not CircuitComponent source ) continue;

			Listen( source, component );
			var value = source.Output( wire.Output );
			if ( value is not null ) component.Accept( wire.Input, value );
		}

		MarkDirty( component );
		Flush();
	}

	/// <summary>
	/// A component went away: it no longer evaluates and leaves its wireless channel. Its inputs keep
	/// their values in case it comes back.
	/// </summary>
	public static void Detach( CircuitComponent component )
	{
		if ( component is null ) return;

		state.Live.Remove( component );
		state.Readouts.Remove( component );
		foreach ( var listeners in state.Listeners.Values ) listeners.Remove( component );
		CircuitBus.Leave( component );
	}

	/// <summary>
	/// Delivers an output's new value down every wire from it.
	/// </summary>
	public static void OutputChanged( CircuitComponent source, CircuitPort port )
	{
		if ( source is null || port is null ) return;

		state.Readouts.Add( source );
		if ( !state.Listeners.TryGetValue( source, out var listeners ) ) return;

		foreach ( var target in listeners.ToArray() )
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
	}

	/// <summary>
	/// Queues a live component to evaluate.
	/// </summary>
	public static void MarkDirty( CircuitComponent component )
	{
		if ( component is null || !state.Live.Contains( component ) ) return;

		state.Readouts.Add( component );
		if ( state.Queued.Add( component ) ) state.Dirty.Enqueue( component );
	}

	/// <summary>
	/// Evaluates queued components until the queue is empty or the loop guard holds the rest
	/// for next tick. Does nothing when called from inside an evaluation.
	/// </summary>
	public static void Flush()
	{
		if ( state.Flushing ) return;

		var policy = CircuitPolicy.Current();
		state.Flushing = true;
		try
		{
			while ( state.Dirty.Count > 0 )
			{
				var component = state.Dirty.Dequeue();
				state.Queued.Remove( component );
				if ( !component.IsValid() || !state.Live.Contains( component ) ) continue;

				state.Evaluations.TryGetValue( component, out var count );
				if ( count >= policy.MaxEvaluationsPerTick || state.Work >= policy.MaxWorkPerTick )
				{
					if ( !state.Deferred.Contains( component ) ) state.Deferred.Add( component );
					continue;
				}

				state.Evaluations[component] = count + 1;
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
	/// Runs one tick of <paramref name="delta"/> seconds: resets the loop guard, prunes dead
	/// wires, evaluates what was held back, runs thinking components, re-sends native outputs
	/// and sends changed readouts. The host runs this once per fixed update; tests call it directly.
	/// </summary>
	public static void Step( float delta )
	{
		state.Tick++;
		state.Work = 0;
		state.Evaluations.Clear();

		Prune();

		foreach ( var component in state.Deferred ) MarkDirty( component );
		state.Deferred.Clear();
		Flush();

		foreach ( var component in state.Live.ToArray() )
		{
			if ( !component.IsValid() || !component.Thinks ) continue;

			try
			{
				component.RunThink( delta );
			}
			catch ( Exception exception )
			{
				Log.Warning( $"Circuit component {component.GameObject?.Name} failed to think: {exception.Message}" );
			}
		}

		Flush();

		foreach ( var component in state.Live )
		{
			if ( component.IsValid() ) component.EmitNative();
		}

		var every = Math.Max( 1, CircuitPolicy.Current().ReadoutEveryTicks );
		if ( state.Tick % every == 0 ) SendReadouts();
	}

	/// <summary>
	/// Runs <see cref="Step"/> once per fixed update, however many components ask.
	/// </summary>
	public static void TickIfDue()
	{
		var now = Time.NowDouble;
		if ( now == state.LastTickTime ) return;

		state.LastTickTime = now;
		Step( Time.Delta );
	}

	/// <summary>
	/// Puts every changed readout on its component now, for the inspect tool.
	/// </summary>
	public static void SendReadouts()
	{
		foreach ( var component in state.Readouts )
		{
			if ( !component.IsValid() ) continue;

			var readout = component.Describe();
			if ( component.Readout != readout ) component.Readout = readout;
		}

		state.Readouts.Clear();
	}

	/// <summary>
	/// Drops wires whose source or link is gone, resetting the inputs they fed, and forgets dead components.
	/// </summary>
	public static void Prune()
	{
		foreach ( var component in state.Live.ToArray() )
		{
			if ( !component.IsValid() )
			{
				Detach( component );
				continue;
			}

			PruneWires( component );
		}

		foreach ( var source in state.Listeners.Keys.ToArray() )
		{
			if ( !source.IsValid() ) state.Listeners.Remove( source );
		}
	}

	static void PruneWires( CircuitComponent component )
	{
		for ( var i = component.Wires.Count - 1; i >= 0; i-- )
		{
			var wire = component.Wires[i];
			if ( wire is not null && wire.IsLive ) continue;

			component.Wires.RemoveAt( i );
			if ( wire is null ) continue;

			if ( component.WireInto( wire.Input ) is null && ResetInput( component, wire.Input ) )
				MarkDirty( component );
		}
	}

	/// <summary>
	/// Puts an input back to its unwired value. Returns whether it changed.
	/// </summary>
	public static bool ResetInput( CircuitComponent component, string inputId )
	{
		var port = component.Ports.FindInput( inputId );
		return port is not null && component.Accept( port.Id, CircuitValue.Default( port.Type ) );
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
