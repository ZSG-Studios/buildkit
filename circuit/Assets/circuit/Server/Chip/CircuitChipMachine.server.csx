//
// Host only. Runs one chip's compiled program.
//

/// <summary>
/// Drives one chip's program: the main body runs when the chip starts, when a trigger input
/// changes, and when an interval, timer, runOnTick or runOnChat says so; event handlers run for
/// tick, chat, input and removed. After every run the outputs are written to the chip's ports,
/// $X snapshots are taken, and plain globals are reset (unless @strict). What the program reads
/// and changes while it runs lives in its <see cref="CircuitChipRuntime"/>.
/// </summary>
public sealed class CircuitChipMachine
{
	CircuitValue[] lastInputs;
	bool executing;
	readonly bool handlesTick;
	readonly bool handlesChat;
	readonly List<string> timerNames = new();

	/// <summary>
	/// A machine running <paramref name="code"/> (which compiled cleanly) on <paramref name="chip"/>.
	/// </summary>
	public CircuitChipMachine( CircuitChipComponent chip, CircuitChipCompiled code )
	{
		Code = code;
		Runtime = new CircuitChipRuntime( chip, code.Globals.Count, code.DeltaCount, code.SiteCount );
		handlesTick = code.Handles( "tick" );
		handlesChat = code.Handles( "chat" );

		foreach ( var global in code.Globals )
		{
			Runtime.Globals[global.Slot] = CircuitChipValues.Default( global.Type );
			if ( global.DeltaSlot >= 0 ) Runtime.Previous[global.DeltaSlot] = 0.0;
		}
	}

	/// <summary>
	/// The compiled program.
	/// </summary>
	public CircuitChipCompiled Code { get; set; }

	/// <summary>
	/// The program's state: globals, flags, timers, quotas and holograms.
	/// </summary>
	public CircuitChipRuntime Runtime { get; set; }

	CircuitChipComponent Chip => Runtime.Chip;

	bool Halted => Runtime.Halted;

	/// <summary>
	/// Runs the main body for the first time (<paramref name="duped"/>: as a pasted or loaded chip).
	/// </summary>
	public void Start( bool duped )
	{
		Runtime.Duped = duped;
		Runtime.First = true;
		lastInputs = ReadInputs();
		RunMain();
		Runtime.First = false;
	}

	/// <summary>
	/// Runs the main body once.
	/// </summary>
	public bool RunMain() => Execute( Code.Main, Code.MainSlots, null );

	/// <summary>
	/// Runs every handler of event <paramref name="name"/> with <paramref name="args"/>.
	/// </summary>
	public void Fire( string name, object[] args )
	{
		if ( !Code.Events.TryGetValue( name, out var handlers ) ) return;

		foreach ( var handler in handlers )
		{
			if ( Halted ) return;
			Execute( handler.Body, handler.Slots, args );
		}
	}

	/// <summary>
	/// The chip's inputs changed: runs the main body once for each changed input that triggers it
	/// (with inputClk() and ~Input set), and the input event once for each changed input.
	/// </summary>
	public void InputsChanged()
	{
		if ( Stale || Halted || executing ) return;

		var now = ReadInputs();
		var inputs = Code.Program.Inputs;
		lastInputs ??= now;

		for ( var i = 0; i < inputs.Count && i < now.Length; i++ )
		{
			if ( now[i] is null || (lastInputs[i] is not null && lastInputs[i].Same( now[i] )) ) continue;

			lastInputs[i] = now[i];
			var name = inputs[i].Name;

			Runtime.TriggerInput = name;
			Runtime.InputClk = true;
			if ( Code.Program.IsTrigger( name ) ) RunMain();
			Fire( "input", new object[] { name } );
			Runtime.InputClk = false;
			Runtime.TriggerInput = null;
		}
	}

	/// <summary>
	/// The owner id this machine's time is charged to (set by the chip host when it starts).
	/// </summary>
	public Guid Owner { get; set; }

	/// <summary>
	/// Seconds of ticks that passed while the machine waited for a turn (a time budget was spent);
	/// the next turn's interval and timers count them, so they run late rather than slow.
	/// </summary>
	public float PendingDelta { get; set; }

	/// <summary>
	/// Whether an input change arrived while the owner's or server's time was spent; the next turn
	/// handles it (the change is still seen, since inputs are compared with the last ones handled).
	/// </summary>
	public bool InputsPending { get; set; }

	/// <summary>
	/// A chat line that arrived while the owner's or server's chip time was spent (the newest one
	/// wins), handled on the chip's next turn. It can no longer be hidden then.
	/// </summary>
	public string PendingSaid { get; set; }

	/// <summary>
	/// Who said <see cref="PendingSaid"/>.
	/// </summary>
	public GameObject PendingSpeaker { get; set; }

	/// <summary>
	/// The Circuit tick of this machine's last turn (-1: none yet). The chip host gives the chips
	/// that waited longest their turns first.
	/// </summary>
	public long LastTurnTick { get; set; } = -1;

	/// <summary>
	/// Whether the program has tick work this tick: a pending input change or chat line, a running
	/// interval or timer, runOnTick, or a tick event. A chip without any costs only its quota
	/// bookkeeping per tick.
	/// </summary>
	public bool WantsTurn => !Halted && (InputsPending || PendingSaid is not null || Runtime.IntervalLeft >= 0 || Runtime.Timers.Count > 0 || Runtime.RunOnTick || handlesTick);

	/// <summary>
	/// Whether the program reacts to chat (runOnChat or a chat event).
	/// </summary>
	public bool HearsChat => !Halted && (Runtime.RunOnChat || handlesChat);

	/// <summary>
	/// Whether the chip can sleep: no tick work, nothing spent in this tick or the last, no quota debt
	/// or slow run to forgive, and its allowances full. A sleeping chip skips the think pass until an input, chat line, reset
	/// or new program wakes it.
	/// </summary>
	public bool Restful
	{
		get
		{
			var r = Runtime;
			var quota = r.Quota;
			return !WantsTurn && !executing && quota.TickOps == 0 && quota.LastTickOps == 0 && quota.OpsDebt <= 0 && quota.TimeDebt <= 0 && quota.SlowRuns == 0
				&& r.Finds.Full && r.Sounds.Full && r.Prints.Full;
		}
	}

	/// <summary>
	/// Closes the quota tick for one tick of <paramref name="delta"/> seconds, publishes the stats
	/// and refills the allowances. Runs every tick for every running chip; allocates nothing.
	/// Returns false when the chip halted (its soft quota ran out).
	/// </summary>
	public bool EndTick( float delta )
	{
		if ( Stale ) return !Halted;
		if ( Halted || executing ) return !Halted;

		var r = Runtime;
		var reason = r.Quota.EndTick( r.Policy );
		Publish();
		if ( reason is not null )
		{
			r.Halt( reason );
			return false;
		}

		r.Finds.Refill( delta );
		r.Sounds.Refill( delta );
		r.Prints.Refill( delta );
		r.Holograms.BeginTick();
		return true;
	}

	/// <summary>
	/// The machine's turn this tick (<paramref name="delta"/> seconds, plus any it waited): handles a
	/// pending input change, then runs a due interval, due timers, runOnTick and the tick event.
	/// </summary>
	public void Turn( float delta )
	{
		if ( Stale || Halted || executing ) return;

		var r = Runtime;
		delta += PendingDelta;
		PendingDelta = 0;
		r.TickDelta = delta;

		if ( InputsPending )
		{
			InputsPending = false;
			InputsChanged();
		}

		if ( PendingSaid is not null && !Halted )
		{
			var said = PendingSaid;
			var speaker = PendingSpeaker;
			PendingSaid = null;
			PendingSpeaker = null;
			if ( speaker.IsValid() ) Chat( speaker, said );
		}

		if ( r.IntervalLeft >= 0 && !Halted )
		{
			r.IntervalLeft -= delta;
			if ( r.IntervalLeft <= 1e-6 )
			{
				r.IntervalLeft = -1;
				r.Clk = true;
				RunMain();
				r.Clk = false;
			}
		}

		if ( r.Timers.Count > 0 && !Halted )
		{
			timerNames.Clear();
			foreach ( var name in r.Timers.Keys ) timerNames.Add( name );

			foreach ( var name in timerNames )
			{
				if ( Halted || !r.Timers.TryGetValue( name, out var left ) ) continue;

				left -= delta;
				if ( left > 1e-6 )
				{
					r.Timers[name] = left;
					continue;
				}

				r.Timers.Remove( name );
				r.ClkName = name;
				RunMain();
				r.ClkName = null;
			}

			timerNames.Clear();
		}

		if ( r.RunOnTick && !Halted )
		{
			r.TickClk = true;
			RunMain();
			r.TickClk = false;
		}

		if ( handlesTick ) Fire( "tick", null );
	}

	/// <summary>
	/// The machine had no turn this tick (a time budget was spent): its tick work waits, and the
	/// <paramref name="delta"/> seconds count towards its next turn.
	/// </summary>
	public void Wait( float delta )
	{
		PendingDelta = Math.Min( PendingDelta + delta, MaxPendingSeconds );
	}

	/// <summary>
	/// The most waited time a turn makes up for, in seconds (an interval or timer is at most this late).
	/// </summary>
	public const float MaxPendingSeconds = 5;

	/// <summary>
	/// One tick passed: closes the quota tick and takes the machine's turn straight away (outside the
	/// host's turn order). For tests and host code that drive a single machine.
	/// </summary>
	public void Think( float delta )
	{
		if ( EndTick( delta ) ) Turn( delta );
	}

	/// <summary>
	/// Someone said <paramref name="message"/>: runs the main body (with runOnChat) and the chat
	/// event. Returns whether the chip asked to hide the message. Ignored while the chip is running
	/// (its own print reaches chat synchronously).
	/// </summary>
	public bool Chat( GameObject speaker, string message )
	{
		if ( Stale || Halted || executing ) return false;

		var r = Runtime;
		r.LastSpeaker = speaker;
		r.LastSaid = message ?? "";
		r.HideChat = false;

		if ( r.RunOnChat )
		{
			r.ChatClk = true;
			RunMain();
			r.ChatClk = false;
		}

		Fire( "chat", new object[] { speaker, r.LastSaid, 0.0 } );
		var hide = r.HideChat;
		r.HideChat = false;
		return hide;
	}

	/// <summary>
	/// The chip is going away (or getting a new program): runs the removed event, then removes its holograms.
	/// </summary>
	public void Remove( bool resetting ) => Remove( resetting, true );

	/// <summary>
	/// The chip is going away (or getting a new program): runs the removed event unless
	/// <paramref name="fire"/> is false (the server's removed-event time is spent during a mass
	/// removal), then removes its holograms.
	/// </summary>
	public void Remove( bool resetting, bool fire )
	{
		if ( fire && !Halted ) Fire( "removed", new object[] { resetting ? 1.0 : 0.0 } );

		Runtime.Timers.Clear();
		Runtime.Holograms.Clear();
	}

	/// <summary>
	/// Whether the program has a 'removed' event.
	/// </summary>
	public bool HandlesRemoved => Code.Handles( "removed" );

	/// <summary>
	/// True from the moment a script reload is noticed until this chip has been compiled again. Nothing runs.
	/// </summary>
	public bool Stale { get; set; }

	// Recoveries this chip alone asked for. A good run does not reset it: error text can quote player input.
	int reloadFailures;

	/// <summary>
	/// Checks the program before dispatch or a queued scripted reset. A stale one asks for every chip to be
	/// compiled again, and waits.
	/// </summary>
	public bool CurrentProgram()
	{
		if ( Stale ) return false;
		var probe = Code.Current;
		if ( probe is not null )
		{
			try { if ( probe() ) return true; }
			catch ( Exception ) { }
		}

		CircuitChipSystem.Invalidate();
		return false;
	}

	static bool ReloadError( string message ) => message is not null &&
		(message.Contains( "Lambda signature has changed" ) || message.Contains( "closure is no longer current" ) ||
		message.Contains( "Cannot retain the generated callback" ) || message.Contains( "captured callback type is no longer available" ));

	bool Execute( System.Func<CircuitChipFrame, int> body, int slots, object[] args )
	{
		var r = Runtime;
		if ( Halted || executing || !Chip.IsValid() ) return false;
		if ( !CurrentProgram() ) return false;
		if ( body is null )
		{
			// A reload dropped the compiled code before the canary noticed.
			CircuitChipSystem.Invalidate();
			return false;
		}

		executing = true;
		LoadInputs();
		r.Quota.Start();
		try
		{
			var frame = CircuitChipFrame.For( r, slots );
			if ( args is not null )
			{
				for ( var i = 0; i < args.Length && i < frame.Locals.Length; i++ ) frame.Locals[i] = args[i];
			}

			body( frame );
		}
		catch ( CircuitChipStop stop )
		{
			if ( stop.Reason is not null ) r.Halt( stop.Reason );
		}
		catch ( Exception exception )
		{
			if ( ReloadError( exception.Message ) )
			{
				// Only the harmless capture can speak for everyone.
				if ( !CircuitChipSystem.ScriptsCurrent() )
				{
					CircuitChipSystem.Invalidate();
					return false;
				}

				if ( reloadFailures < 2 )
				{
					reloadFailures++;
					CircuitChipSystem.Retire( this );
					return false;
				}
			}

			var nested = (exception.Message ?? "").Contains( "nested", StringComparison.OrdinalIgnoreCase );
			r.Halt( (nested ? "Calls are nested too deeply (too much recursion?)" : "Runtime error: " + exception.Message) + r.Where() );
		}
		finally
		{
			r.Quota.Stop();
			executing = false;
			r.Depth = 0;
			r.Frames = 0;
			r.Line = 0;
			r.File = "";
		}

		if ( Halted ) return false;

		WriteOutputs();
		foreach ( var global in Code.Globals )
		{
			if ( global.DeltaSlot >= 0 ) r.Previous[global.DeltaSlot] = r.Globals[global.Slot];
			if ( global.Kind == CircuitChipGlobalKind.Plain && !Code.Program.Strict ) r.Globals[global.Slot] = CircuitChipValues.Default( global.Type );
		}

		// The measure is timed into the tick's CPU time, so the soft time quota covers it too.
		r.Quota.Start();
		var memory = CircuitChipMemory.Check( r );
		r.Quota.Stop();
		if ( memory is not null )
		{
			r.Halt( memory );
			return false;
		}

		return true;
	}

	CircuitValue[] ReadInputs()
	{
		var inputs = Code.Program.Inputs;
		var values = new CircuitValue[inputs.Count];
		for ( var i = 0; i < inputs.Count; i++ ) values[i] = Chip.Input( inputs[i].Name );
		return values;
	}

	void LoadInputs()
	{
		foreach ( var global in Code.Globals )
		{
			if ( global.Kind != CircuitChipGlobalKind.Input ) continue;
			Runtime.Globals[global.Slot] = CircuitChipValues.FromCircuit( Chip.Input( global.Name ), global.Type );
		}
	}

	void WriteOutputs()
	{
		foreach ( var global in Code.Globals )
		{
			if ( global.Kind != CircuitChipGlobalKind.Output ) continue;
			Chip.SetOutput( global.Name, CircuitChipValues.ToCircuit( Runtime.Globals[global.Slot], global.Port ) );
		}
	}

	void Publish()
	{
		if ( !Chip.IsValid() ) return;

		var quota = Runtime.Quota;
		var micro = (int)Math.Round( quota.LastTickMs * 1000 );
		if ( Chip.Ops != quota.LastTickOps ) Chip.Ops = quota.LastTickOps;
		if ( Chip.CpuMicroseconds != micro ) Chip.CpuMicroseconds = micro;
	}
}
