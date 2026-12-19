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

	/// <summary>
	/// A machine running <paramref name="code"/> (which compiled cleanly) on <paramref name="chip"/>.
	/// </summary>
	public CircuitChipMachine( CircuitChipComponent chip, CircuitChipCompiled code )
	{
		Code = code;
		Runtime = new CircuitChipRuntime( chip, code.Globals.Count, code.DeltaCount, code.SiteCount );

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
		if ( Halted || executing ) return;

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
	/// One tick passed: closes the quota tick, then runs a due interval, due timers, runOnTick and
	/// the tick event.
	/// </summary>
	public void Think( float delta )
	{
		if ( Halted || executing ) return;

		var r = Runtime;
		var reason = r.Quota.EndTick( r.Policy );
		Publish();
		if ( reason is not null )
		{
			r.Halt( reason );
			return;
		}

		r.TickDelta = delta;
		r.Finds.Refill( delta );
		r.Sounds.Refill( delta );
		r.Prints.Refill( delta );
		r.Holograms.BeginTick();

		if ( r.IntervalLeft >= 0 )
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

		foreach ( var name in r.Timers.Keys.ToList() )
		{
			if ( Halted || !r.Timers.ContainsKey( name ) ) continue;

			r.Timers[name] -= delta;
			if ( r.Timers[name] > 1e-6 ) continue;

			r.Timers.Remove( name );
			r.ClkName = name;
			RunMain();
			r.ClkName = null;
		}

		if ( r.RunOnTick && !Halted )
		{
			r.TickClk = true;
			RunMain();
			r.TickClk = false;
		}

		Fire( "tick", null );
	}

	/// <summary>
	/// Someone said <paramref name="message"/>: runs the main body (with runOnChat) and the chat
	/// event. Returns whether the chip asked to hide the message. Ignored while the chip is running
	/// (its own print reaches chat synchronously).
	/// </summary>
	public bool Chat( GameObject speaker, string message )
	{
		if ( Halted || executing ) return false;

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
	public void Remove( bool resetting )
	{
		if ( !Halted ) Fire( "removed", new object[] { resetting ? 1.0 : 0.0 } );

		Runtime.Timers.Clear();
		Runtime.Holograms.Clear();
	}

	bool Execute( System.Func<CircuitChipFrame, int> body, int slots, object[] args )
	{
		var r = Runtime;
		if ( Halted || executing || body is null || !Chip.IsValid() ) return false;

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
