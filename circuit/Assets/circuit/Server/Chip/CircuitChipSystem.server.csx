//
// Host only. Runs every chip.
//

/// <summary>
/// The Chip host: compiles a chip's program when it comes alive (placed, loaded or pasted) or
/// gets a new one, declares its ports, and hands it inputs, ticks, chat and removal. Also the
/// small lookups the libraries share (owners, players, access, hologram counts).
/// </summary>
public static class CircuitChipSystem
{
	static readonly CircuitChipSystemState state = new();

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
	/// </summary>
	public static void Evaluate( CircuitChipComponent chip )
	{
		if ( !chip.IsValid() ) return;

		var machine = Machine( chip );
		if ( machine is not null )
		{
			machine.InputsChanged();
			return;
		}

		if ( !state.Failed.Contains( chip ) ) Load( chip );
	}

	/// <summary>
	/// One tick passed for <paramref name="chip"/>.
	/// </summary>
	public static void Think( CircuitChipComponent chip, float delta )
	{
		if ( !chip.IsValid() ) return;

		if ( state.Resets.Remove( chip ) )
		{
			Restart( chip );
			return;
		}

		Machine( chip )?.Think( delta );
	}

	/// <summary>
	/// The chip went away: runs its removed event and removes its holograms.
	/// </summary>
	public static void Removed( CircuitChipComponent chip )
	{
		if ( chip is null ) return;

		Machine( chip )?.Remove( false );
		Forget( chip );
	}

	/// <summary>
	/// Someone said something: lets <paramref name="chip"/> react. Returns whether it hid the
	/// message. Chips only hear players who have a pawn (so a speaker is never null and can't
	/// match a pawnless owner), and hideChat only hides the chip owner's own lines unless the
	/// policy's HideOthersChat allows more.
	/// </summary>
	public static bool Chat( CircuitChipComponent chip, Connection sender, string message )
	{
		var machine = Machine( chip );
		var speaker = PlayerObject( sender );
		if ( machine is null || speaker is null ) return false;

		var hide = machine.Chat( speaker, message );
		if ( !hide || CircuitChipPolicy.Current().HideOthersChat ) return hide;

		var owner = chip.IsValid() ? OwnerOf( chip.GameObject ) : null;
		return owner is not null && owner.Id == sender.Id;
	}

	/// <summary>
	/// Compiles the chip's saved program and starts it. Returns the diagnostics (empty when it runs).
	/// A chip whose owner already runs MaxChipsPerPlayer chips (placed some other way, or pasted)
	/// doesn't start.
	/// </summary>
	public static List<CircuitChipDiagnostic> Load( CircuitChipComponent chip )
	{
		if ( OverLimit( chip ) ) return new List<CircuitChipDiagnostic> { CircuitChipDiagnostic.At( "", 0, 0, chip.Error ) };

		var bundle = new CircuitChipBundle { Source = chip.Source ?? "", Includes = chip.IncludeMap() };
		var code = Compile( bundle );
		var fresh = state.Fresh.Remove( chip );
		Start( chip, code, !fresh );
		return code.Diagnostics;
	}

	/// <summary>
	/// Compiles <paramref name="bundle"/> under the policy's limits.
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

		return CircuitChipCompiler.Compile( bundle, policy.MaxIncludes );
	}

	/// <summary>
	/// Gives <paramref name="chip"/> a new program: stops the old one, stores the source and
	/// includes, re-declares the ports (keeping wires that still fit) and starts it.
	/// </summary>
	public static void Program( CircuitChipComponent chip, CircuitChipBundle bundle, CircuitChipCompiled code )
	{
		Machine( chip )?.Remove( true );
		Forget( chip );

		chip.Source = bundle.Source ?? "";
		chip.Includes = bundle.Includes.Select( x => new CircuitChipInclude { Path = x.Key, Source = x.Value } ).ToList();
		if ( OverLimit( chip ) ) return;

		Start( chip, code, false );
	}

	/// <summary>
	/// Whether the chip's owner already runs MaxChipsPerPlayer other chips. If so the chip is
	/// marked failed with an error saying so (and doesn't start).
	/// </summary>
	static bool OverLimit( CircuitChipComponent chip )
	{
		var limit = CircuitChipPolicy.Current().MaxChipsPerPlayer;
		var owner = OwnerOf( chip.GameObject );
		if ( owner is null || limit <= 0 || RunningOf( owner, chip ) < limit ) return false;

		Forget( chip );
		state.Failed.Add( chip );
		chip.Error = $"Too many chips (at most {limit} per player)";
		return true;
	}

	/// <summary>
	/// Starts <paramref name="chip"/> again from scratch, as if just placed.
	/// </summary>
	public static void Restart( CircuitChipComponent chip )
	{
		Machine( chip )?.Remove( true );
		Forget( chip );
		state.Fresh.Add( chip );
		Load( chip );
	}

	/// <summary>
	/// Asks for <paramref name="chip"/> to restart on its next tick (reset()).
	/// </summary>
	public static void RequestReset( CircuitChipComponent chip )
	{
		if ( chip.IsValid() ) state.Resets.Add( chip );
	}

	static void Start( CircuitChipComponent chip, CircuitChipCompiled code, bool duped )
	{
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
		state.Machines[chip] = machine;
		machine.Start( duped );
	}

	static void Forget( CircuitChipComponent chip )
	{
		state.Machines.Remove( chip );
		state.Failed.Remove( chip );
		state.Fresh.Remove( chip );
		state.Resets.Remove( chip );
	}

	/// <summary>
	/// Declares <paramref name="spec"/> on the chip. Wires into or out of it whose port is gone
	/// or now carries an incompatible kind are removed; the rest stay.
	/// </summary>
	public static void ApplyPorts( CircuitChipComponent chip, string spec )
	{
		var ports = CircuitChipPortSpec.Parse( spec );

		foreach ( var wire in chip.Wires.ToList() )
		{
			if ( wire is null ) continue;

			var port = ports.FirstOrDefault( x => x.IsInput && string.Equals( x.Name, wire.Input, StringComparison.OrdinalIgnoreCase ) );
			var output = (wire.Source as CircuitComponent)?.Ports.FindOutput( wire.Output );
			if ( port is null || output is null || !CircuitTypes.Compatible( output.Type, port.Type ) ) RemoveWire( chip, wire );
		}

		if ( chip.Scene is not null )
		{
			foreach ( var target in chip.Scene.GetAllComponents<CircuitComponent>().ToList() )
			{
				foreach ( var wire in target.Wires.ToList() )
				{
					if ( wire is null || wire.Source != chip ) continue;

					var port = ports.FirstOrDefault( x => !x.IsInput && string.Equals( x.Name, wire.Output, StringComparison.OrdinalIgnoreCase ) );
					var input = target.Ports.FindInput( wire.Input );
					if ( port is null || input is null || !CircuitTypes.Compatible( port.Type, input.Type ) ) RemoveWire( target, wire );
				}
			}
		}

		chip.PortSpec = spec ?? "";
		chip.Redeclare();
	}

	static void RemoveWire( CircuitComponent target, CircuitWire wire )
	{
		target.Wires.Remove( wire );
		if ( wire.Link.IsValid() ) wire.Link.Destroy();
		if ( CircuitSystem.ResetInput( target, wire.Input ) ) CircuitSystem.MarkDirty( target );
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
		if ( player is null || Game.ActiveScene is null ) return null;
		return Game.ActiveScene.GetAllComponents<Player>().FirstOrDefault( x => x.IsValid() && x.Network.Owner == player )?.GameObject;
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
	/// How many holograms the chips of <paramref name="owner"/> have together.
	/// </summary>
	public static int HologramsOf( Connection owner )
	{
		var count = 0;
		foreach ( var machine in state.Machines.Values )
		{
			if ( machine.Runtime.Chip.IsValid() && machine.Runtime.Owner == owner ) count += machine.Runtime.Holograms.Count;
		}

		return count;
	}

	/// <summary>
	/// How many chips <paramref name="owner"/> has running, not counting <paramref name="except"/>.
	/// </summary>
	public static int RunningOf( Connection owner, CircuitChipComponent except = null )
	{
		var count = 0;
		foreach ( var machine in state.Machines )
		{
			if ( machine.Key != except && machine.Key.IsValid() && OwnerOf( machine.Key.GameObject ) == owner ) count++;
		}

		return count;
	}

	/// <summary>
	/// How many chips <paramref name="owner"/> has placed (running or not).
	/// </summary>
	public static int ChipsOf( Connection owner )
	{
		if ( owner is null || Game.ActiveScene is null ) return 0;
		return Game.ActiveScene.GetAllComponents<CircuitChipComponent>().Count( x => x.IsValid() && OwnerOf( x.GameObject ) == owner );
	}
}
