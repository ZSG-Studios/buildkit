//
// Host only. Runs every chip.
//

/// <summary>
/// The Chip host: compiles a chip's program when it comes alive (placed, loaded or pasted) or
/// gets a new one, declares its ports, and hands it inputs, ticks, chat and removal. Also the
/// small lookups the libraries share (owners, players, access, hologram counts).
///
/// Chips share the host's time fairly: every tick each running chip closes its quota tick (cheap,
/// no allocation), and chips with tick work (intervals, timers, runOnTick, a tick event, a held
/// input change) take turns one per owner in rotation, each owner within OwnerTimePerTickMs and
/// all of them within ServerTimePerTickMs. A chip that misses its turn waits for the next tick
/// with its time carried over, so its timers run late rather than slow. Input runs are charged to
/// the same budgets; once they are spent, the change is held for the chip's next turn.
/// </summary>
public static class CircuitChipSystem
{
	static readonly CircuitChipSystemState state = new();
	static readonly List<CircuitChipMachine> listeners = new();

	/// <summary>
	/// The bookkeeping, for tests and diagnostics.
	/// </summary>
	public static CircuitChipSystemState State() => state;

	/// <summary>
	/// The machine running <paramref name="chip"/>, or null when it isn't running.
	/// </summary>
	public static CircuitChipMachine Machine( CircuitChipComponent chip ) => chip is not null && state.Machines.TryGetValue( chip, out var machine ) ? machine : null;

	/// <summary>
	/// The program state of <paramref name="chip"/>, or null when it isn't running.
	/// </summary>
	public static CircuitChipRuntime Runtime( CircuitChipComponent chip ) => Machine( chip )?.Runtime;

	/// <summary>
	/// The chip's inputs changed, or it just came alive: runs it, compiling it first if needed.
	/// The run is charged to its owner's time; when that (or the server's) is spent this tick, the
	/// change is held for the chip's next turn.
	/// </summary>
	public static void Evaluate( CircuitChipComponent chip )
	{
		if ( !chip.IsValid() ) return;

		Wake( chip );

		var machine = Machine( chip );
		if ( machine is not null )
		{
			if ( machine.Stale || machine.InputsPending || !HasTime( machine.Owner ) )
			{
				machine.InputsPending = true;
				return;
			}

			var before = machine.Runtime.Quota.TickMs;
			machine.InputsChanged();
			Spend( machine.Owner, machine.Runtime.Quota.TickMs - before );
			return;
		}

		if ( !state.Failed.Contains( chip ) ) TryLoad( chip );
	}

	/// <summary>
	/// Compiles and starts a chip that came alive without a program running. One the tool just
	/// programmed starts at once (the tool checked its owner's compile rate). A pasted, duplicated or
	/// loaded one starts only within its owner's compile rate (CompilesPerSecond; a cached program is
	/// free) and chip time; otherwise it waits in <see cref="CircuitChipSystemState.Loads"/> and is
	/// tried again on later ticks. Returns whether it was loaded now.
	/// </summary>
	public static bool TryLoad( CircuitChipComponent chip )
	{
		if ( !chip.IsValid() ) return false;
		if ( state.Fresh.Contains( chip ) )
		{
			state.Loads.Remove( chip );
			Load( chip );
			return true;
		}

		if ( OverLimit( chip ) ) return false;

		var owner = CircuitSystem.OwnerOf( chip );
		if ( !HasTime( owner ) || !MayCompile( chip, owner ) )
		{
			state.Loads.Add( chip );
			Wake( chip );
			return false;
		}

		state.Loads.Remove( chip );
		Load( chip );
		return true;
	}

	static bool MayCompile( CircuitChipComponent chip, Guid owner )
	{
		var policy = CircuitChipPolicy.Current();
		if ( policy.CompilesPerSecond <= 0 ) return true;
		if ( IsCached( new CircuitChipBundle { Source = chip.Source ?? "", Includes = chip.IncludeMap() } ) ) return true;

		return CircuitLimits.Compiles().TryUse( owner, Time.NowDouble, policy.CompilesPerSecond );
	}

	/// <summary>
	/// Whether <paramref name="bundle"/> compiled cleanly before and is still cached (starting it costs no compile).
	/// </summary>
	public static bool IsCached( CircuitChipBundle bundle )
	{
		var policy = CircuitChipPolicy.Current();
		if ( policy.CompileCacheEntries <= 0 || bundle is null || bundle.Length > policy.MaxSourceChars ) return false;

		// An obsolete entry must not waive the owner's compile charge.
		CircuitChipLibrary.Table();
		return state.Cache.ContainsKey( CacheKey( bundle, policy.MaxIncludes ) );
	}

	/// <summary>
	/// One tick passed for <paramref name="chip"/>: a reset it asked for (when its owner's compile
	/// rate allows), then its quota tick. A chip with tick work queues for a turn in <see cref="Step"/>.
	/// </summary>
	public static void Think( CircuitChipComponent chip, float delta )
	{
		if ( !chip.IsValid() ) return;
		if ( state.Loads.Contains( chip ) )
		{
			TryLoad( chip );
			return;
		}

		if ( state.Resets.Contains( chip ) )
		{
			ScriptedReset( chip );
			return;
		}

		var machine = Machine( chip );
		if ( machine is not null && machine.Stale ) return;
		if ( machine is null || !machine.EndTick( delta ) )
		{
			// Nothing to run (not compiled, failed or halted): sleep until something changes.
			CircuitSystem.SetThinking( chip, false );
			return;
		}

		machine.Owner = CircuitSystem.OwnerOf( chip );
		if ( !machine.WantsTurn )
		{
			if ( machine.Restful ) CircuitSystem.SetThinking( chip, false );
			return;
		}

		if ( !state.Turns.TryGetValue( machine.Owner, out var turns ) )
		{
			turns = state.SpareTurns.Count > 0 ? state.SpareTurns.Pop() : new List<CircuitChipMachine>();
			state.Turns[machine.Owner] = turns;
		}

		state.Ring.Add( machine.Owner );
		turns.Add( machine );
	}

	/// <summary>
	/// Wakes a sleeping chip so it thinks again (something changed for it).
	/// </summary>
	public static void Wake( CircuitChipComponent chip ) => CircuitSystem.SetThinking( chip, true );

	/// <summary>
	/// The chip pass of one tick (run by CircuitSystem.Step after the thinkers): gives the queued
	/// chips their turns, one per owner in rotation, starting with the owner after the last one
	/// served last tick (<see cref="CircuitChipSystemState.Ring"/>), while the owner's and the
	/// server's time lasts. Within one owner the chips that waited longest go first, so with many
	/// busy chips each runs about every (chips / turns per tick) ticks instead of in bursts. The rest
	/// wait for the next tick.
	/// </summary>
	public static void Step( float delta )
	{
		Roll();
		Recover();
		var ring = state.Ring;
		var owners = state.TurnOwners;
		owners.Clear();

		// The ring keeps its order across ticks; owners with no turn this tick leave it.
		for ( var i = 0; i < ring.Count; i++ )
		{
			var owner = ring.At( i );
			if ( state.Turns.TryGetValue( owner, out var list ) && list.Count > 0 ) owners.Add( owner );
		}

		if ( owners.Count < ring.Count )
		{
			leaving.Clear();
			for ( var i = 0; i < ring.Count; i++ )
			{
				var owner = ring.At( i );
				if ( !state.Turns.TryGetValue( owner, out var list ) || list.Count == 0 ) leaving.Add( owner );
			}

			foreach ( var owner in leaving ) ring.Remove( owner );
			leaving.Clear();
		}

		if ( owners.Count > 0 ) TakeTurns( delta );
	}

	// Apart from Step, which runs every tick: a method with a lambda in it may allocate before it gets there.
	static void TakeTurns( float delta )
	{
		var ring = state.Ring;
		var owners = state.TurnOwners;
		var count = owners.Count;
		var tick = CircuitSystem.State().Tick;
		// Keep the comparison within this pass. A static callback can outlive its script.
		Comparison<CircuitChipMachine> byLastTurn = null;
		foreach ( var owner in owners )
		{
			var list = state.Turns[owner];
			if ( list.Count <= 1 ) continue;
			byLastTurn ??= ( CircuitChipMachine a, CircuitChipMachine b ) => a.LastTurnTick.CompareTo( b.LastTurnTick );
			list.Sort( byLastTurn );
		}

		// This pass uses a fixed owner order. Only the last successful turn sets the next start.
		var lastServed = -1;
		for ( var round = 0; ; round++ )
		{
			var any = false;
			for ( var i = 0; i < count; i++ )
			{
				var owner = owners[i];
				var turns = state.Turns[owner];
				if ( round >= turns.Count ) continue;

				any = true;
				var machine = turns[round];
				if ( !HasTime( owner ) )
				{
					machine.Wait( delta );
					state.TurnsWaited++;
					continue;
				}

				var before = machine.Runtime.Quota.TickMs;
				machine.LastTurnTick = tick;
				machine.Turn( delta );
				Spend( owner, machine.Runtime.Quota.TickMs - before );
				state.TurnsRun++;
				lastServed = i;
			}

			if ( !any ) break;
		}

		if ( lastServed >= 0 ) ring.Served( owners[lastServed] );

		foreach ( var owner in owners )
		{
			var list = state.Turns[owner];
			list.Clear();
			state.Turns.Remove( owner );
			if ( state.SpareTurns.Count < 64 ) state.SpareTurns.Push( list );
		}

		owners.Clear();
	}

	static readonly List<Guid> leaving = new();


	/// <summary>
	/// Whether <paramref name="owner"/>'s chips may still run this tick: the server's chip time
	/// (ServerTimePerTickMs) and the owner's (OwnerTimePerTickMs) aren't spent. The budgets apply as
	/// set: raising a chip's SoftTimePerTickMs doesn't raise them. The first run of a tick always
	/// fits, so one run can pass a budget by at most TimePerRunMs.
	/// </summary>
	public static bool HasTime( Guid owner )
	{
		Roll();
		var policy = CircuitChipPolicy.Current();
		// The lane follows the policy as it is now (a host may change it between ticks).
		state.Chips.LimitMs = policy.ServerTimePerTickMs;
		if ( !state.Chips.Has() ) return false;
		if ( policy.OwnerTimePerTickMs > 0 && Spent( owner ) >= policy.OwnerTimePerTickMs ) return false;
		return true;
	}

	/// <summary>
	/// The chip time <paramref name="owner"/>'s chips used this tick, in milliseconds.
	/// </summary>
	public static double Spent( Guid owner )
	{
		Roll();
		return state.OwnerSpent.TryGetValue( owner, out var spent ) ? spent : 0;
	}

	/// <summary>
	/// The chip went away: runs its removed event and removes its holograms. The 'removed' events of
	/// all chips share RemovedEventMsPerTick per step: once that is spent (a cleanup or an undo
	/// removing many chips at once), the rest of that step's removed chips skip their event, so a
	/// mass removal costs at most that plus one run (TimePerRunMs).
	/// </summary>
	public static void Removed( CircuitChipComponent chip )
	{
		if ( chip is null ) return;

		var machine = Machine( chip );
		if ( machine is not null )
		{
			Roll();
			var lane = state.RemovedEvents;
			lane.LimitMs = CircuitChipPolicy.Current().RemovedEventMsPerTick;
			var fire = !machine.Runtime.Halted && machine.HandlesRemoved;
			if ( fire && !lane.Has() )
			{
				fire = false;
				state.RemovedSkipped++;
			}

			var before = machine.Runtime.Quota.TickMs;
			machine.Remove( false, fire );
			if ( fire )
			{
				Lane( lane, machine.Runtime.Quota.TickMs - before );
				state.RemovedRun++;
			}
		}

		Forget( chip );
	}

	/// <summary>
	/// Someone said something: lets <paramref name="chip"/> react. Returns whether it hid the
	/// message. Chips only hear players who have a pawn (so a speaker is never null and can't
	/// match a pawnless owner), and hideChat only hides the chip owner's own lines unless the
	/// policy's HideOthersChat allows more. A chip that doesn't listen to chat costs nothing.
	/// </summary>
	public static bool Chat( CircuitChipComponent chip, Connection sender, string message )
	{
		var machine = Machine( chip );
		if ( machine is null || !machine.HearsChat ) return false;

		var speaker = PlayerObject( sender );
		return speaker is not null && Hear( chip, machine, sender, speaker, message );
	}

	/// <summary>
	/// One chat line for every chip (the runner calls this once per line): the speaker must be
	/// under ChatRunsPerSpeakerPerSecond and have a pawn (looked up once), and only chips that
	/// listen to chat run, each within its owner's and the server's chip time (a chip over it gets
	/// the line on its next turn instead). Returns whether any chip hid it.
	/// </summary>
	public static bool ChatAll( Connection sender, string message )
	{
		if ( sender is null || state.Machines.Count == 0 ) return false;
		if ( !state.ChatSpeakers.TryUse( sender.Id, Time.NowDouble, CircuitChipPolicy.Current().ChatRunsPerSpeakerPerSecond ) ) return false;

		listeners.Clear();
		foreach ( var machine in state.Machines.Values )
		{
			if ( machine.HearsChat ) listeners.Add( machine );
		}

		if ( listeners.Count == 0 ) return false;

		var speaker = PlayerObject( sender );
		var hide = false;
		if ( speaker is not null )
		{
			foreach ( var machine in listeners )
			{
				var chip = machine.Runtime.Chip;
				if ( chip.IsValid() && Machine( chip ) == machine && Hear( chip, machine, sender, speaker, message ) ) hide = true;
			}
		}

		listeners.Clear();
		return hide;
	}

	static bool Hear( CircuitChipComponent chip, CircuitChipMachine machine, Connection sender, GameObject speaker, string message )
	{
		Wake( chip );
		if ( !HasTime( machine.Owner ) )
		{
			// Over the owner's or server's chip time: the line waits for the chip's next turn.
			machine.PendingSaid = message ?? "";
			machine.PendingSpeaker = speaker;
			state.ChatsHeld++;
			return false;
		}

		var before = machine.Runtime.Quota.TickMs;
		var hide = machine.Chat( speaker, message );
		Spend( machine.Owner, machine.Runtime.Quota.TickMs - before );
		if ( !hide || CircuitChipPolicy.Current().HideOthersChat ) return hide;

		var owner = chip.IsValid() ? OwnerOf( chip.GameObject ) : null;
		return owner is not null && owner.Id == sender.Id;
	}

	/// <summary>
	/// Compiles the chip's saved program and starts it. Returns the diagnostics (empty when it runs).
	/// A chip whose owner already runs MaxChipsPerPlayer chips (placed some other way, or pasted)
	/// doesn't start.
	/// </summary>
	public static List<CircuitChipDiagnostic> Load( CircuitChipComponent chip ) => Load( chip, null );

	static List<CircuitChipDiagnostic> Load( CircuitChipComponent chip, CircuitChipQuota carry )
	{
		if ( OverLimit( chip ) ) return new List<CircuitChipDiagnostic> { CircuitChipDiagnostic.At( "", 0, 0, chip.Error ) };

		var bundle = new CircuitChipBundle { Source = chip.Source ?? "", Includes = chip.IncludeMap() };
		var code = Compile( bundle );
		var fresh = state.Fresh.Remove( chip ) | state.Unpasted.Remove( chip );
		Start( chip, code, !fresh, carry );
		return code.Diagnostics;
	}

	/// <summary>
	/// Compiles <paramref name="bundle"/> under the policy's limits. A program compiled before
	/// (the same source and includes, compiled cleanly) is taken from the cache: compiled code holds
	/// no per-chip state, so many chips can share it.
	/// </summary>
	public static CircuitChipCompiled Compile( CircuitChipBundle bundle )
	{
		var policy = CircuitChipPolicy.Current();
		if ( bundle.Length > policy.MaxSourceChars )
		{
			var tooBig = new CircuitChipCompiled();
			tooBig.Diagnostics.Add( CircuitChipDiagnostic.At( "", 0, 0, $"The program is too big ({bundle.Length} characters, at most {policy.MaxSourceChars})" ) );
			return tooBig;
		}

		// Fresh placements can reach Compile without first asking IsCached.
		CircuitChipLibrary.Table();
		var size = policy.CompileCacheEntries;
		var key = size > 0 ? CacheKey( bundle, policy.MaxIncludes ) : null;
		if ( key is not null && state.Cache.TryGetValue( key, out var cached ) ) return cached;

		state.Compiles++;
		var code = CircuitChipCompiler.Compile( bundle, policy.MaxIncludes );
		if ( key is null || !code.Ok ) return code;

		state.Cache[key] = code;
		state.CacheOrder.Enqueue( key );
		while ( state.CacheOrder.Count > size ) state.Cache.Remove( state.CacheOrder.Dequeue() );
		return code;
	}

	/// <summary>
	/// Scripts were reloaded: nothing compiled before can be trusted. Every running chip waits to be compiled
	/// again, and a chip that had failed gets another try.
	/// </summary>
	public static void Invalidate()
	{
		state.Invalidations++;
		ClearCache();
		state.LibraryForGeneration = null;
		state.Canary = new CircuitChipCompiled();
		foreach ( var pair in state.Machines )
		{
			pair.Value.Stale = true;
			state.Stale.Add( pair.Key );
			Wake( pair.Key );
		}

		RetryFailed();
	}

	// On a later tick: compiles nothing in this call.
	static void RetryFailed()
	{
		foreach ( var chip in state.Failed.ToList() )
		{
			state.Failed.Remove( chip );
			if ( state.Placed.Contains( chip ) ) state.Unpasted.Add( chip );
			state.Loads.Add( chip );
			Wake( chip );
		}
	}

	/// <summary>False when the canary stopped answering, so scripts were reloaded.</summary>
	public static bool ScriptsCurrent() => state.Canary is null || Answers( state.Canary );

	/// <summary>
	/// Compiles one chip again, fresh, and leaves every other chip alone.
	/// </summary>
	public static void Retire( CircuitChipMachine machine )
	{
		var chip = machine.Runtime.Chip;
		if ( Machine( chip ) != machine ) return;

		state.LibraryForGeneration = null;
		ClearCache();
		machine.Stale = true;
		state.Stale.Add( chip );
		Wake( chip );
	}

	static bool Answers( CircuitChipCompiled code )
	{
		try { return code.Current is not null && code.Current(); }
		catch ( Exception ) { return false; }
	}

	// At most one compile a tick, within the owner's compile rate and chip time.
	static void Recover()
	{
		if ( state.Canary is null ) state.Canary = new CircuitChipCompiled();
		else if ( !Answers( state.Canary ) ) Invalidate();
		if ( state.Stale.Count == 0 ) return;

		CircuitChipComponent next = null;
		var gone = new List<CircuitChipComponent>();
		foreach ( var chip in state.Stale )
		{
			if ( !chip.IsValid() || Machine( chip ) is null )
			{
				gone.Add( chip );
				continue;
			}

			var owner = CircuitSystem.OwnerOf( chip );
			if ( !HasTime( owner ) || !MayCompile( chip, owner ) ) continue;
			next = chip;
			break;
		}

		foreach ( var chip in gone ) state.Stale.Remove( chip );
		if ( next is null ) return;
		state.Stale.Remove( next );
		Recompile( next );
	}

	// The runtime holds everything the chip knows, so a program with the same layout takes it over as it is.
	static void Recompile( CircuitChipComponent chip )
	{
		var old = Machine( chip );
		CircuitChipCompiled code;
		try { code = Compile( new CircuitChipBundle { Source = chip.Source ?? "", Includes = chip.IncludeMap() } ); }
		catch ( Exception error )
		{
			Lose( chip, "Scripts changed and this program could not be compiled: " + error.Message );
			return;
		}

		if ( !code.Ok )
		{
			Lose( chip, code.Diagnostics.Count > 0 ? code.Diagnostics[0].ToString() : "The program didn't compile" );
			return;
		}

		state.Recovered++;
		if ( SameLayout( old.Code, code ) )
		{
			old.Code = code;
			old.Stale = false;
			old.InputsPending = true;
			Wake( chip );
			return;
		}

		// The compiler itself changed: start again, keeping what @persist held.
		var kept = new Dictionary<string, object>();
		foreach ( var global in old.Code.Globals )
		{
			if ( global.Kind == CircuitChipGlobalKind.Persist )
				kept[global.Type + " " + global.Name] = old.Runtime.Globals[global.Slot];
		}

		var carry = old.Runtime.Quota;
		var duped = old.Runtime.Duped;
		old.Remove( true, false );
		Forget( chip );
		Start( chip, code, duped, carry, kept );
	}

	static void Lose( CircuitChipComponent chip, string error )
	{
		Machine( chip )?.Remove( true, false );
		Forget( chip );
		state.Failed.Add( chip );
		chip.Error = error;
	}

	static bool SameLayout( CircuitChipCompiled a, CircuitChipCompiled b )
	{
		if ( a.PortSpec != b.PortSpec || a.DeltaCount != b.DeltaCount || a.SiteCount != b.SiteCount ||
			a.Globals.Count != b.Globals.Count || a.Events.Count != b.Events.Count ) return false;
		foreach ( var name in a.Events.Keys )
		{
			if ( !b.Events.ContainsKey( name ) ) return false;
		}

		for ( var i = 0; i < a.Globals.Count; i++ )
		{
			var x = a.Globals[i];
			var y = b.Globals[i];
			if ( x.Name != y.Name || x.Type != y.Type || x.Kind != y.Kind || x.Slot != y.Slot || x.DeltaSlot != y.DeltaSlot )
				return false;
		}

		return true;
	}

	/// <summary>
	/// Forgets every cached program.
	/// </summary>
	public static void ClearCache()
	{
		state.Cache.Clear();
		state.CacheOrder.Clear();
	}

	static string CacheKey( CircuitChipBundle bundle, int maxIncludes )
	{
		var key = new System.Text.StringBuilder( bundle.Length + 64 );
		key.Append( maxIncludes ).Append( '\u0001' ).Append( bundle.Source ?? "" );
		foreach ( var include in bundle.Includes.OrderBy( x => x.Key, StringComparer.Ordinal ) )
			key.Append( '\u0001' ).Append( include.Key ).Append( '\u0002' ).Append( include.Value ?? "" );
		return key.ToString();
	}

	/// <summary>
	/// Gives <paramref name="chip"/> a new program: stops the old one, stores the source and
	/// includes, re-declares the ports (keeping wires only for the same layout) and starts it.
	/// </summary>
	public static void Program( CircuitChipComponent chip, CircuitChipBundle bundle, CircuitChipCompiled code )
	{
		Machine( chip )?.Remove( true );
		Forget( chip );

		chip.Source = bundle.Source ?? "";
		chip.Includes = bundle.Includes.Select( x => new CircuitChipInclude { Path = x.Key, Source = x.Value } ).ToList();
		if ( OverLimit( chip ) ) return;

		Start( chip, code, false, null );
	}

	/// <summary>
	/// Whether the chip's owner already runs MaxChipsPerPlayer other chips. If so the chip is
	/// marked failed with an error saying so (and doesn't start).
	/// </summary>
	static bool OverLimit( CircuitChipComponent chip )
	{
		var limit = CircuitChipPolicy.Current().MaxChipsPerPlayer;
		// Counted under the owner id Circuit keys the chip by, so a player who left (or a simulated
		// owner in a test) is held to the same cap.
		var owner = CircuitSystem.OwnerOf( chip );
		if ( owner == Guid.Empty || limit <= 0 || CircuitSystem.RunningBy( owner, chip ) < limit ) return false;

		Forget( chip );
		state.Failed.Add( chip );
		chip.Error = $"Too many chips (at most {limit} per player)";
		return true;
	}

	/// <summary>
	/// Starts <paramref name="chip"/> again from scratch, as if just placed, with a clean quota
	/// (the tool's reset).
	/// </summary>
	public static void Restart( CircuitChipComponent chip ) => Restart( chip, false );

	static void Restart( CircuitChipComponent chip, bool keepDebt )
	{
		var old = keepDebt ? Machine( chip )?.Runtime.Quota : null;
		Machine( chip )?.Remove( true );
		Forget( chip );
		state.Fresh.Add( chip );
		Load( chip, old );
	}

	/// <summary>
	/// Asks for <paramref name="chip"/> to restart on its next tick (reset()).
	/// </summary>
	public static void RequestReset( CircuitChipComponent chip )
	{
		if ( !chip.IsValid() ) return;

		state.Resets.Add( chip );
		Wake( chip );
	}

	/// <summary>
	/// Restarts a chip that called reset(), if its owner's compile rate (CompilesPerSecond, the
	/// window the chip tool uses too) allows one now; otherwise the reset waits for a later tick.
	/// The chip keeps its quota debts, so resetting can't wipe the soft quota. Returns whether it restarted.
	/// </summary>
	static bool ScriptedReset( CircuitChipComponent chip )
	{
		// The request belongs to the old program. Reject it before consuming a
		// compile token or running removal and startup on behalf of obsolete code.
		var machine = Machine( chip );
		if ( machine is null || !machine.CurrentProgram() )
		{
			// A reload keeps the request: it is served once the chip has been compiled again.
			if ( machine is null ) state.Resets.Remove( chip );
			return false;
		}

		var owner = CircuitSystem.OwnerOf( chip );
		if ( !CircuitLimits.Compiles().TryUse( owner, Time.NowDouble, CircuitChipPolicy.Current().CompilesPerSecond ) ) return false;

		state.Resets.Remove( chip );
		Restart( chip, true );
		return true;
	}

	static void Start( CircuitChipComponent chip, CircuitChipCompiled code, bool duped, CircuitChipQuota carry,
		Dictionary<string, object> kept = null )
	{
		if ( !duped ) state.Placed.Add( chip );

		if ( !code.Ok )
		{
			state.Failed.Add( chip );
			chip.Error = code.Diagnostics.Count > 0 ? code.Diagnostics[0].ToString() : "The program didn't compile";
			chip.ChipName = code.Program?.Name ?? "";
			return;
		}

		chip.Error = "";
		chip.ChipName = code.Program.Name;
		ApplyPorts( chip, code.PortSpec );

		var machine = new CircuitChipMachine( chip, code );
		machine.Owner = CircuitSystem.OwnerOf( chip );
		machine.Runtime.Quota.Carry( carry );
		if ( kept is not null )
		{
			foreach ( var global in code.Globals )
			{
				if ( global.Kind == CircuitChipGlobalKind.Persist && kept.TryGetValue( global.Type + " " + global.Name, out var value ) )
					machine.Runtime.Globals[global.Slot] = value;
			}
		}
		state.Machines[chip] = machine;
		CircuitSystem.SetRunning( chip, true );
		Wake( chip );
		machine.Start( duped );
		Spend( machine.Owner, machine.Runtime.Quota.TickMs );
	}

	/// <summary>
	/// The chip is gone for good. <see cref="Removed"/> also runs for one that is only disabled, which must still
	/// count as placed when it comes back.
	/// </summary>
	public static void Destroyed( CircuitChipComponent chip )
	{
		if ( chip is null ) return;

		Forget( chip );
		state.Placed.Remove( chip );
		state.Unpasted.Remove( chip );
	}

	static void Forget( CircuitChipComponent chip )
	{
		// Remember a placement that never got to start, such as one over the limit.
		if ( state.Fresh.Contains( chip ) ) state.Placed.Add( chip );
		state.Machines.Remove( chip );
		state.Failed.Remove( chip );
		state.Fresh.Remove( chip );
		state.Resets.Remove( chip );
		state.Loads.Remove( chip );
		state.Stale.Remove( chip );
		CircuitSystem.SetRunning( chip, false );
	}

	/// <summary>
	/// An upload resets native and Circuit links before starting a new layout.
	/// Direct host programming must not retain compatible Circuit wires either.
	/// Rehydrating a saved matching spec only rebuilds the local port table.
	/// </summary>
	public static void ApplyPorts( CircuitChipComponent chip, string spec )
	{
		spec ??= "";
		if ( spec != (chip.PortSpec ?? "") )
		{
			if ( chip.Wires.Count != 0 || CircuitSystem.State().Listeners.ContainsKey( chip ) )
				CircuitDisconnect.All( chip );
			chip.PortSpec = spec;
		}
		chip.Redeclare();
	}

	/// <summary>
	/// Whether anything is wired to output <paramref name="name"/> of <paramref name="chip"/>.
	/// </summary>
	public static bool IsOutputWired( CircuitChipComponent chip, string name )
	{
		if ( !CircuitSystem.State().Listeners.TryGetValue( chip, out var targets ) ) return false;

		return targets.Any( target => target.IsValid() && target.Wires.Any( wire => wire is not null && wire.Source == chip && wire.IsLive
			&& string.Equals( wire.Output, name, StringComparison.OrdinalIgnoreCase ) ) );
	}

	/// <summary>
	/// The player who owns <paramref name="go"/> (or an ancestor), or null.
	/// </summary>
	public static Connection OwnerOf( GameObject go )
	{
		if ( !go.IsValid() ) return null;
		return go.Components.Get<Ownable>( FindMode.Enabled | FindMode.Disabled | FindMode.InSelf | FindMode.InAncestors )?.Owner;
	}

	/// <summary>
	/// The object of <paramref name="player"/>'s pawn, or null.
	/// </summary>
	public static GameObject PlayerObject( Connection player )
	{
		var scene = Game.ActiveScene;
		if ( player is null || scene is null ) return null;

		var host = CircuitSystem.State();
		var runner = host.Runner;
		// A removed event can still ask for a pawn after the runner has gone. Never
		// retain that lookup or put it into the next scene's cache.
		var cache = runner.IsValid() && runner.Scene == scene;
		var players = cache ? runner.Players : new Dictionary<Guid, GameObject>();
		if ( !cache || host.Tick != runner.PlayersAt || (players.TryGetValue( player.Id, out var known ) && !known.IsValid()) )
		{
			if ( cache ) runner.PlayersAt = host.Tick;
			state.PlayerScans++;
			players.Clear();
			foreach ( var pawn in scene.GetAllComponents<Player>() )
			{
				var owner = pawn.IsValid() ? pawn.Network.Owner : null;
				if ( owner is not null ) players[owner.Id] = pawn.GameObject;
			}
		}

		return players.TryGetValue( player.Id, out var found ) && found.IsValid() ? found : null;
	}

	/// <summary>
	/// Whether the chip's owner may change <paramref name="go"/> (push it with applyForce).
	/// </summary>
	public static bool MayChange( CircuitChipRuntime runtime, GameObject go )
	{
		var owner = runtime.Owner;
		return owner is not null && go.IsValid() && OwnableExtensions.HasAccess( go, owner );
	}

	/// <summary>
	/// How many holograms the chips of <paramref name="owner"/> have together. O(1): kept as
	/// holograms come and go.
	/// </summary>
	public static int HologramsOf( Connection owner ) => state.HologramsByOwner.TryGetValue( owner?.Id ?? Guid.Empty, out var count ) ? count : 0;

	/// <summary>
	/// How many holograms the chips counted under owner id <paramref name="owner"/> have together. O(1).
	/// </summary>
	public static int HologramsOf( Guid owner ) => state.HologramsByOwner.TryGetValue( owner, out var count ) ? count : 0;

	/// <summary>
	/// How many chips <paramref name="owner"/> has running, not counting <paramref name="except"/>.
	/// O(the owner's chips), never a walk of the server's.
	/// </summary>
	public static int RunningOf( Connection owner, CircuitChipComponent except = null ) => owner is null ? 0 : CircuitSystem.RunningBy( owner.Id, except );

	/// <summary>
	/// How many chips <paramref name="owner"/> has placed (running or not). O(the owner's chips).
	/// </summary>
	public static int ChipsOf( Connection owner ) => owner is null ? 0 : CircuitSystem.ChipsBy( owner.Id );

	// Charges one run of ms (the chip's own CPU time, as its quota measured it on CircuitClock, so
	// gates and other chips its outputs ran aren't counted twice) to its owner and to the chip lane.
	static void Spend( Guid owner, double ms )
	{
		if ( !(ms > 0) ) return;

		Roll();
		state.OwnerSpent.TryGetValue( owner, out var spent );
		state.OwnerSpent[owner] = spent + ms;
		Lane( state.Chips, ms );
	}

	// Charges an item of ms already measured to a lane (the quota-measured time of a run, so nested
	// runs aren't counted twice), through the stamped budget's ChargeMs.
	static void Lane( CircuitTickBudget lane, double ms )
	{
		if ( !(ms >= 0) ) return;

		lane.ChargeMs( ms );
	}

	// A new Circuit tick: the owners' time and the chip lanes start over. A window runs from one
	// step to the next, so chat and input runs between steps count toward the step before.
	static void Roll()
	{
		var tick = CircuitSystem.State().Tick;
		if ( tick == state.SpentAt ) return;

		state.SpentAt = tick;
		if ( state.OwnerSpent.Count > 0 ) state.OwnerSpent.Clear();
		var policy = CircuitChipPolicy.Current();
		state.Chips.Begin( policy.ServerTimePerTickMs, false );
		state.RemovedEvents.Begin( policy.RemovedEventMsPerTick, false );
	}
}
