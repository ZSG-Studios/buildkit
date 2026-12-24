//
// Host only. Per-player limits on placing components and making wires.
//

/// <summary>
/// Checks a player's requests against CircuitPolicy before the host acts: how many components and
/// wires they have (and the server has), and how fast they place components, wire, press buttons,
/// change what they watch, play sounds and update screens. Counts come from CircuitSystem's
/// per-owner bookkeeping, so a check is O(1) however big the server is. The host hooks run these;
/// CircuitSpawner and CircuitWiring themselves don't, so host code (and tests) can still use them freely.
/// </summary>
public static class CircuitLimits
{
	/// <summary>
	/// The id the server-wide sound window is kept under.
	/// </summary>
	public static readonly Guid Everyone = new Guid( "c1c0170e-0000-4000-8000-000000000001" );

	static readonly CircuitRateLimit spawns = new();
	static readonly CircuitRateLimit links = new();
	static readonly CircuitRateLimit sounds = new();
	static readonly CircuitRateLimit soundsTotal = new();
	static readonly CircuitRateLimit compiles = new();
	static readonly CircuitRateLimit watches = new();
	static readonly CircuitRateLimit presses = new();
	static readonly CircuitAllowance display = new();

	/// <summary>
	/// The spawn rate window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Spawns() => spawns;

	/// <summary>
	/// The wire rate window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Links() => links;

	/// <summary>
	/// The per-owner sound rate window (emitters and chips), for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Sounds() => sounds;

	/// <summary>
	/// The server-wide sound window (kept under <see cref="Everyone"/>), for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit SoundsTotal() => soundsTotal;

	/// <summary>
	/// The chip compile window (checks, uploads, tool resets and scripted resets).
	/// </summary>
	public static CircuitRateLimit Compiles() => compiles;

	/// <summary>
	/// The readout watch window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Watches() => watches;

	/// <summary>
	/// The button press window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Presses() => presses;

	/// <summary>
	/// The per-owner screen character allowance, for tests and diagnostics.
	/// </summary>
	public static CircuitAllowance Display() => display;

	/// <summary>
	/// Forgets every player's recent spawns, wires, sounds, chip compiles, watches, presses and screen sends.
	/// </summary>
	public static void Reset()
	{
		spawns.Clear();
		links.Clear();
		sounds.Clear();
		soundsTotal.Clear();
		compiles.Clear();
		watches.Clear();
		presses.Clear();
		display.Clear();
	}

	/// <summary>
	/// Whether <paramref name="go"/> belongs to a root that is waiting to be removed: one in
	/// Circuit's removal queue, or any root flagged NotSaved that isn't one of Circuit's own transient
	/// objects (a chip's hologram) or a player. Every addon's removal queue flags the roots it takes
	/// NotSaved at once, so this keeps tools and chips off another addon's pending roots without a
	/// shared tag or type. The host hooks refuse such targets with 'circuit.refuse.no_target'.
	/// </summary>
	public static bool IsPendingRoot( GameObject go )
	{
		if ( !go.IsValid() ) return false;
		if ( CircuitRemoval.IsPending( go ) ) return true;

		var root = go.Root;
		if ( !root.IsValid() || (root.Flags & GameObjectFlags.NotSaved) == 0 ) return false;
		if ( root.Components.Get<CircuitChipHologram>( FindMode.EverythingInSelf ) is not null ) return false;
		return root.Components.Get<Player>( FindMode.EverythingInSelfAndDescendants ) is null;
	}

	/// <summary>
	/// <see cref="IsPendingRoot"/> for a component's object.
	/// </summary>
	public static bool IsPendingTarget( Component component ) => component.IsValid() && IsPendingRoot( component.GameObject );

	/// <summary>
	/// How many live Circuit components <paramref name="player"/> owns. O(1).
	/// </summary>
	public static int Owned( Connection player ) => player is null ? 0 : CircuitSystem.OwnedBy( player.Id );

	/// <summary>
	/// How many wires feed <paramref name="player"/>'s live components. O(1).
	/// </summary>
	public static int Wires( Connection player ) => player is null ? 0 : CircuitSystem.WiresOf( player.Id );

	/// <summary>
	/// Why <paramref name="player"/> can't place another component now, or null. Counts the
	/// spawn against their rate when it's allowed.
	/// </summary>
	public static string CheckEdit( Connection player )
	{
		if ( player is null ) return "circuit.refuse.unavailable";
		return spawns.TryUse( player.Id, Time.NowDouble, CircuitPolicy.Current().SpawnsPerSecond ) ? null : "circuit.refuse.too_fast";
	}

	public static string CheckSpawn( Connection player )
	{
		if ( player is null ) return "circuit.refuse.unavailable";

		var policy = CircuitPolicy.Current();
		if ( policy.MaxComponentsPerPlayer > 0 && Owned( player ) >= policy.MaxComponentsPerPlayer ) return "circuit.refuse.component_limit";
		if ( policy.MaxComponentsTotal > 0 && CircuitSystem.State().Live.Count >= policy.MaxComponentsTotal ) return "circuit.refuse.component_limit";
		if ( !spawns.TryUse( player.Id, Time.NowDouble, policy.SpawnsPerSecond ) ) return "circuit.refuse.too_fast";

		return null;
	}

	/// <summary>
	/// Why <paramref name="player"/> can't make another wire now, or null. Counts the wire against
	/// their rate when it's allowed.
	/// </summary>
	public static string CheckLink( Connection player )
	{
		if ( player is null ) return "circuit.refuse.unavailable";
		if ( !links.TryUse( player.Id, Time.NowDouble, CircuitPolicy.Current().LinksPerSecond ) ) return "circuit.refuse.too_fast";

		return null;
	}

	/// <summary>
	/// The Spawn hook: the player's limits, then <see cref="CircuitSpawner.Spawn"/>.
	/// </summary>
	public static CircuitHostResult Spawn( CircuitSpawnRequest request )
	{
		if ( CircuitVoice.Disabled( request?.Entry ) ) return CircuitHostResult.Refuse( "circuit.voice.pending" );
		if ( IsPendingRoot( request?.WeldTo ) ) return CircuitHostResult.Refuse( "circuit.refuse.no_target" );

		if ( request?.Caller is not null && CircuitCatalog.IsExcluded( request.Entry ) )
			return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );
		var reason = CheckSpawn( request?.Caller );
		return reason is null ? CircuitSpawner.Spawn( request ) : CircuitHostResult.Refuse( reason );
	}

	internal static bool Full( Connection caller, CircuitComponent target )
	{
		var max = CircuitPolicy.Current().MaxWiresPerPlayer;
		if ( max <= 0 || caller is null ) return false;
		var owner = target.Owner;
		return Wires( caller ) >= max || (owner is not null && owner.Id != caller.Id && CircuitSystem.WiresOf( owner.Id ) >= max);
	}

	/// <summary>
	/// The Link hook: the player's wire cap (a new wire, not one replacing the input's wire), their
	/// wire rate, then <see cref="CircuitWiring.Link"/>.
	/// </summary>
	public static CircuitHostResult Link( CircuitLinkRequest request )
	{
		if ( IsPendingTarget( request?.Source ) || IsPendingTarget( request?.Target ) ) return CircuitHostResult.Refuse( "circuit.refuse.no_target" );

		if ( request?.Target is { } target && target.IsValid() && (request.Combine != 0 || target.WireInto( request.Input ) is null) &&
			Full( request.Caller, target ) ) return CircuitHostResult.Refuse( "circuit.refuse.wire_limit" );

		var reason = CheckLink( request?.Caller );
		return reason is null ? CircuitWiring.Link( request ) : CircuitHostResult.Refuse( reason );
	}

	/// <summary>
	/// The Unlink hook: the player's wire rate (unwiring counts as wiring), then <see cref="CircuitWiring.Unlink"/>.
	/// Unwiring an input that has no wire is refused before the rate, so it doesn't use up a wire.
	/// </summary>
	public static string Unlink( Connection caller, CircuitComponent target, string input )
	{
		if ( IsPendingTarget( target ) ) return "circuit.refuse.no_target";
		if ( caller is not null && target.IsValid() && target.WireInto( input ) is null ) return "circuit.refuse.no_wire";

		return CheckLink( caller ) ?? CircuitWiring.Unlink( caller, target, input );
	}

	/// <summary>
	/// The Unwire hook: removes every wire leaving <paramref name="source"/>'s output for a player,
	/// one rate use for the whole port (one click, however many inputs it fed). Refused before the
	/// rate when the output has no live wire, so clicking a quiet output uses none. Targets come
	/// from CircuitSystem's listener map, so the walk costs the output's own fan-out.
	/// </summary>
	public static string Unwire( Connection caller, CircuitComponent source, string output )
	{
		if ( IsPendingTarget( source ) ) return "circuit.refuse.no_target";
		if ( caller is not null && !HasLiveOutgoing( source, output ) ) return "circuit.refuse.no_wire";

		return CheckLink( caller ) ?? UnwireNow( caller, source, output );
	}

	/// <summary>
	/// Whether any live wire leaves <paramref name="source"/>'s <paramref name="output"/>.
	/// </summary>
	public static bool HasLiveOutgoing( CircuitComponent source, string output )
	{
		if ( !source.IsValid() || string.IsNullOrEmpty( output ) ) return false;

		var listeners = CircuitSystem.State().Listeners;
		if ( !listeners.TryGetValue( source, out var targets ) ) return false;

		foreach ( var target in targets )
		{
			if ( !target.IsValid() ) continue;

			foreach ( var wire in target.Wires )
			{
				if ( wire is null || wire.Source != source ) continue;
				if ( string.Equals( wire.Output, output, StringComparison.OrdinalIgnoreCase ) ) return true;
			}
		}

		return false;
	}

	// Removes every wire leaving source.output, through CircuitWiring (which releases group pairs
	// and recounts), then evaluates once. The target list is copied first: removal mutates it.
	static string UnwireNow( Connection caller, CircuitComponent source, string output )
	{
		var listeners = CircuitSystem.State().Listeners;
		if ( !listeners.TryGetValue( source, out var targets ) ) return "circuit.refuse.no_wire";

		var fed = new List<CircuitComponent>();
		foreach ( var target in targets )
		{
			if ( !target.IsValid() ) continue;
			var found = false;
			foreach ( var wire in target.Wires )
			{
				if ( wire is null || wire.Source != source || !string.Equals( wire.Output, output, StringComparison.OrdinalIgnoreCase ) ) continue;
				if ( !CircuitWiring.CanRemove( caller, target, wire ) ) return "circuit.refuse.not_yours";
				found = true;
			}
			if ( found ) fed.Add( target );
		}

		var removed = 0;
		foreach ( var target in fed )
		{
			foreach ( var wire in target.Wires.ToList() )
			{
				if ( wire is null || wire.Source != source || !string.Equals( wire.Output, output, StringComparison.OrdinalIgnoreCase ) ) continue;

				CircuitWiring.RemoveWire( target, wire );
				removed++;
			}
		}

		if ( removed > 0 ) CircuitSystem.Flush();
		return null;
	}

	/// <summary>
	/// Whether <paramref name="component"/> may start a sound at <paramref name="now"/>: under its
	/// owner's sound rate (SoundsPerPlayerPerSecond, all of one player's emitters and chips together;
	/// components nobody owns share one window) and the server's (SoundsPerSecondTotal). Counts the
	/// sound when it's allowed.
	/// </summary>
	public static bool CheckSound( CircuitComponent component, double now )
	{
		if ( !component.IsValid() ) return false;

		var limits = CircuitPolicy.Current().Components;
		var owner = component.Owner?.Id ?? Guid.Empty;
		if ( !soundsTotal.Fits( Everyone, now, limits.SoundsPerSecondTotal ) ) return false;
		if ( !sounds.TryUse( owner, now, limits.SoundsPerPlayerPerSecond ) ) return false;

		soundsTotal.TryUse( Everyone, now, limits.SoundsPerSecondTotal );
		return true;
	}

	/// <summary>
	/// Only new watches spend ReadoutWatchesPerSecond. Releasing or failing to switch
	/// stops the previous readout even when the window is full.
	/// Only a component the viewer may see is watched (any, in Sandbox).
	/// </summary>
	public static void Watch( Connection viewer, CircuitComponent target )
	{
		if ( viewer is null ) return;

		if ( !target.IsValid() )
		{
			CircuitSystem.Watch( viewer, null );
			return;
		}

		if ( CircuitSystem.State().Watches.TryGetValue( viewer.Id, out var watch ) && watch.Target == target ) return;
		var admitted = watches.TryUse( viewer.Id, Time.NowDouble, CircuitPolicy.Current().ReadoutWatchesPerSecond );
		CircuitSystem.Watch( viewer, admitted ? target : null );
	}

	/// <summary>
	/// Whether <paramref name="caller"/> may press or release <paramref name="button"/> at
	/// <paramref name="now"/>: under PressesPerSecond, their pawn within MaxPressDistance of it, and a
	/// button also in their sight.
	/// </summary>
	public static bool CheckPress( CircuitComponent button, Connection caller, double now )
	{
		if ( !button.IsValid() || caller is null ) return false;

		var limits = CircuitPolicy.Current().Components;
		if ( !presses.TryUse( caller.Id, now, limits.PressesPerSecond ) ) return false;
		if ( limits.MaxPressDistance <= 0 ) return true;

		var pawn = CircuitChipSystem.PlayerObject( caller );
		if ( !pawn.IsValid() || pawn.WorldPosition.Distance( button.WorldPosition ) > limits.MaxPressDistance ) return false;
		// Keypads and door fittings aim and trace for themselves.
		return button is not CircuitButton || CircuitInteract.InSight( pawn, button );
	}

	/// <summary>
	/// Whether <paramref name="screen"/> may send <paramref name="chars"/> characters at
	/// <paramref name="now"/> under its owner's DisplayCharsPerPlayerPerSecond. Counts them when allowed.
	/// </summary>
	public static bool CheckDisplay( CircuitComponent screen, int chars, double now )
	{
		if ( !screen.IsValid() ) return false;

		return display.TryUse( CircuitSystem.OwnerOf( screen ), now, chars, CircuitPolicy.Current().Components.DisplayCharsPerPlayerPerSecond );
	}
}
