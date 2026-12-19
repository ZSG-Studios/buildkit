//
// Host only. Per-player limits on placing components and making wires.
//

/// <summary>
/// Checks a player's spawn and wire requests against CircuitPolicy before the host acts: how many
/// components they own and how fast they place components and wires. The host hooks run these;
/// CircuitSpawner and CircuitWiring themselves don't, so host code (and tests) can still use them freely.
/// </summary>
public static class CircuitLimits
{
	static readonly CircuitRateLimit spawns = new();
	static readonly CircuitRateLimit links = new();
	static readonly CircuitRateLimit sounds = new();
	static readonly CircuitRateLimit compiles = new();

	/// <summary>
	/// The spawn rate window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Spawns() => spawns;

	/// <summary>
	/// The wire rate window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Links() => links;

	/// <summary>
	/// The per-owner sound rate window, for tests and diagnostics.
	/// </summary>
	public static CircuitRateLimit Sounds() => sounds;

	/// <summary>
	/// The chip compile window (checks, uploads and resets), which the chip tool's host actions use.
	/// </summary>
	public static CircuitRateLimit Compiles() => compiles;

	/// <summary>
	/// Forgets every player's recent spawns, wires, sounds and chip compiles.
	/// </summary>
	public static void Reset()
	{
		spawns.Clear();
		links.Clear();
		sounds.Clear();
		compiles.Clear();
	}

	/// <summary>
	/// How many Circuit components <paramref name="player"/> owns in the active scene.
	/// </summary>
	public static int Owned( Connection player )
	{
		if ( player is null || Game.ActiveScene is null ) return 0;

		var count = 0;
		foreach ( var component in Game.ActiveScene.GetAll<CircuitComponent>() )
		{
			if ( !component.IsValid() || component.GameObject.IsDestroyed ) continue;
			if ( component.Owner?.Id == player.Id ) count++;
		}

		return count;
	}

	/// <summary>
	/// Why <paramref name="player"/> can't place another component now, or null. Counts the
	/// spawn against their rate when it's allowed.
	/// </summary>
	public static string CheckSpawn( Connection player )
	{
		if ( player is null ) return "circuit.refuse.unavailable";

		var policy = CircuitPolicy.Current();
		if ( policy.MaxComponentsPerPlayer > 0 && Owned( player ) >= policy.MaxComponentsPerPlayer ) return "circuit.refuse.component_limit";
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
		var reason = CheckSpawn( request?.Caller );
		return reason is null ? CircuitSpawner.Spawn( request ) : CircuitHostResult.Refuse( reason );
	}

	/// <summary>
	/// The Link hook: the player's wire rate, then <see cref="CircuitWiring.Link"/>.
	/// </summary>
	public static CircuitHostResult Link( CircuitLinkRequest request )
	{
		var reason = CheckLink( request?.Caller );
		return reason is null ? CircuitWiring.Link( request ) : CircuitHostResult.Refuse( reason );
	}

	/// <summary>
	/// The Unlink hook: the player's wire rate (unwiring counts as wiring), then <see cref="CircuitWiring.Unlink"/>.
	/// Unwiring an input that has no wire is refused before the rate, so it doesn't use up a wire.
	/// </summary>
	public static string Unlink( Connection caller, CircuitComponent target, string input )
	{
		if ( caller is not null && target.IsValid() && target.WireInto( input ) is null ) return "circuit.refuse.no_wire";

		return CheckLink( caller ) ?? CircuitWiring.Unlink( caller, target, input );
	}

	/// <summary>
	/// Whether <paramref name="component"/> may start a sound at <paramref name="now"/> under its owner's sound rate
	/// (the policy's SoundsPerPlayerPerSecond, for all of one player's emitters together; components
	/// nobody owns share one window). Counts the sound when it's allowed.
	/// </summary>
	public static bool CheckSound( CircuitComponent component, double now )
	{
		if ( !component.IsValid() ) return false;

		var owner = component.Owner?.Id ?? Guid.Empty;
		return sounds.TryUse( owner, now, CircuitPolicy.Current().Components.SoundsPerPlayerPerSecond );
	}
}
