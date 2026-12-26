/// <summary>
/// The host side of Chip, as hooks. The chip component and tool are shared, but compiling and
/// running programs happens only on the host, in Server/Chip/*.server.csx, which fills these in
/// when it loads. On clients there is no host object: chips do nothing there and the tool refuses
/// with <c>circuit.refuse.unavailable</c>.
/// </summary>
public class CircuitChipHostApi
{
	public virtual void Evaluate( CircuitChipComponent chip ) { }
	public virtual void Think( CircuitChipComponent chip, float delta ) { }
	public virtual void Removed( CircuitChipComponent chip ) { }
	public virtual void Destroyed( CircuitChipComponent chip ) { }
	public virtual bool Chat( CircuitChipComponent chip, Connection sender, string message ) => false;
	public virtual CircuitChipResult Upload( CircuitChipRequest request ) => null;
	public virtual CircuitChipResult Check( CircuitChipRequest request ) => null;
	public virtual CircuitChipResult Reset( CircuitChipRequest request ) => null;
}

public sealed class CircuitChipHostHooks
{
	public CircuitChipHostApi Host { get; set; }

	/// <summary>
	/// A chip's inputs changed (or it just came alive): run it.
	/// </summary>
	public void Evaluate( CircuitChipComponent chip ) => Host?.Evaluate( chip );

	/// <summary>
	/// One Circuit tick passed for a chip: run its timers and tick events.
	/// </summary>
	public void Think( CircuitChipComponent chip, float delta ) => Host?.Think( chip, delta );

	/// <summary>
	/// A chip went away: stop it and remove what it made.
	/// </summary>
	public void Removed( CircuitChipComponent chip ) => Host?.Removed( chip );

	/// <summary>
	/// A chip is gone for good, not just disabled: forget everything about it.
	/// </summary>
	public void Destroyed( CircuitChipComponent chip ) => Host?.Destroyed( chip );

	/// <summary>
	/// A player said something in chat. Returns true when a chip asked to hide the message.
	/// </summary>
	public bool Chat( CircuitChipComponent chip, Connection sender, string message ) => Host is null ? false : Host.Chat( chip, sender, message );

	/// <summary>
	/// Places a chip, or uploads a program into one, for a player.
	/// </summary>
	public CircuitChipResult Upload( CircuitChipRequest request ) => Host?.Upload( request );

	/// <summary>
	/// Compiles an uploaded program without placing it, for the editor's error list.
	/// </summary>
	public CircuitChipResult Check( CircuitChipRequest request ) => Host?.Check( request );

	/// <summary>
	/// Restarts a player's chip (or clears its error) as if it had just been placed.
	/// </summary>
	public CircuitChipResult Reset( CircuitChipRequest request ) => Host?.Reset( request );
}

/// <summary>
/// Where shared Chip code reaches the host side.
/// </summary>
public static class CircuitChipHost
{
	static readonly CircuitChipHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/Chip/CircuitChipServerHost.server.csx, unset on clients.
	/// </summary>
	public static CircuitChipHostHooks Hooks() => hooks;
}
